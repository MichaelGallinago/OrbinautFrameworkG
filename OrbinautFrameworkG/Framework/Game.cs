using System.Runtime.CompilerServices;
using Framework.Audio;
using Framework.Background;
using Framework.Core;
using Framework.Deformation;
using Framework.Fade;
using Framework.Input;
using Framework.Localization;
using Framework.Network;
using Framework.Objects.Gui;
using Framework.Palette;
using Framework.Player.Debug;
using Framework.Rooms;
using Framework.Rooms.StageDirectors;
using Framework.Save;
using Framework.Social;
using Framework.Utilities;
using Framework.Window;
using Godot;

namespace Framework;

public sealed partial class Game : Node
{
    public const int GameSpeedDefault = 60;
    public const int GameSpeedFast = 180;
    public const int GameSpeedSlow = 5;
    public const int PhysicsTickRateDefault = 60;
    public const int ActSingle = 3;

    public const float GlobalGravity = 0.21875f;
    public const int RingsThreshold = 100;
    public const int ScoreThreshold = 50000;

    private const string AutoloadNotInitializedMessage = "Game autoload is not initialised.";

    private static Game? _current;

    private readonly SimulationClock _clock = new();

    public static Game Current
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get
        {
            if (_current is not null) return _current;
            if (Engine.GetMainLoop() is not SceneTree tree)
                throw new InvalidOperationException(AutoloadNotInitializedMessage);
            Game? autoload = tree.Root.FindDirectChild<Game>();
            _current = autoload ?? throw new InvalidOperationException(AutoloadNotInitializedMessage);
            return autoload;
        }
        set => _current = value;
    }

    public static bool HasCurrent =>
        _current is not null ||
        (Engine.GetMainLoop() is SceneTree tree && tree.Root.FindDirectChild<Game>() is not null);

    public static SessionSnapshot? LastSession
    {
        get => GameSceneNavigator.LastSession;
        set => GameSceneNavigator.LastSession = value;
    }

    public static int PendingGuiSaveRemainingTicks
    {
        get => GameSceneNavigator.PendingGuiSaveRemainingTicks;
        set => GameSceneNavigator.PendingGuiSaveRemainingTicks = value;
    }

    public bool AllowPause { get; set; }
    public GuiPause? PauseMenu { get; set; }

    /// <summary>
    ///     Whether gameplay pausing can currently be enabled.
    /// </summary>
    public bool CanPause =>
        AllowPause && State != GameState.StopAll && PauseMenu is null && Room.HasCurrent &&
        !SceneLoader.IsLoading && !RoomSpawner.IsLoadingRoom;

    public bool DevMode { get; set; } = true;
    public bool EnableDebugMode { get; set; }
    public bool DebugCollision { get; set; }
    public int GameSpeed => _clock.GameSpeed;
    public int PhysicsTickRate => _clock.PhysicsTickRate;

    /// <summary>
    ///     Simulation step multiplier relative to the default 60 Hz tick rate.
    /// </summary>
    public float StepScale => _clock.StepScale;

    /// <summary>
    ///     Whether the current physics tick advances 60 Hz base-step systems.
    /// </summary>
    public bool AdvanceBaseStep => _clock.AdvanceBaseStep;

    /// <summary>
    ///     Fractional progress in <c>[0, 1)</c> since the last 60 Hz base step; always zero at 60 Hz.
    /// </summary>
    public float BaseStepFraction => _clock.BaseStepFraction;

    public GameHotkeyController Hotkeys { get; } = new();
    public GameplayRules Rules { get; } = new();
    public StageMetadata Stage { get; } = new();
    public GameSessionState Session { get; } = new();
    public GiantRingSession GiantRings { get; } = new();

    public InputSystem Input { get; } = new();
    public FadeMachine Fade { get; } = new();
    public DeformationSystem Deformation { get; } = new();
    public PaletteSystem Palette { get; } = new();
    public AudioSystem? Audio { get; private set; }

    public GameState State { get; private set; }

    /// <summary>
    ///     60 Hz simulation frame counter; assigning during a physics step also updates the sub-step accumulator.
    /// </summary>
    public int FrameCounter
    {
        get => _clock.FrameCounter;
        set => _clock.SetFrameCounter(value, InPhysicsStep);
    }

    public int RenderFrameCounter { get; private set; }
    public bool InPhysicsStep { get; private set; }
    public float OscillationAngle => _clock.OscillationAngle;
    public int ScreenCount { get; private set; } = 1;

    /// <summary>
    ///     Whether native Godot transform sync is deferred until render when running above 60 Hz.
    /// </summary>
    public static bool DeferNativeTransforms { get; private set; }

    public GameCatalog Catalog
    {
        get => field ??= LoadCatalog();
        private set;
    }

    [Export(PropertyHint.File, "*.tres,*.res")]
    public string CatalogPath { get; set; } = string.Empty;

    public override void _EnterTree()
    {
        Current = this;
        _ = Catalog;
        Loc.LoadTranslations();
        WindowManager.Attach(GetWindow());
        WindowManager.ResolutionChanged += OnResolutionChanged;
        SetGameSpeed(GameSpeedDefault);
        Hotkeys.EnsureInputActions();
        Hotkeys.SyncState();
    }

    public override void _ExitTree()
    {
        WindowManager.ResolutionChanged -= OnResolutionChanged;
        WindowManager.Detach(GetWindow());
        Deformation.Shutdown();

        if (_current != this) return;

        DiscordRpcSystem.Shutdown();
        SaveSystem.Flush();
        _current = null;
    }

    public override void _Ready()
    {
        GameSetup.EnsureInitialized(this);
        PlayerDebugCatalog.DefaultResource = Catalog.DefaultDebugSpawnResource;

        Catalog.CollisionDatabase.RegisterAll();
    }

    public override void _PhysicsProcess(double delta)
    {
        if (SceneLoader.IsLoading || !Room.HasCurrent || RoomSpawner.IsLoadingRoom) return;

        HardwareInputReader.AllowRenderFrameCache = PhysicsTickRate > GameSpeedDefault;
        try
        {
            if (LanSession.IsActive)
            {
                Hotkeys.Update(this);
                if (SceneLoader.IsLoading || !IsInsideTree()) return;
                LanLockstep.ProcessTick(this);
                return;
            }

            PhysicsStep();
        }
        finally
        {
            HardwareInputReader.AllowRenderFrameCache = false;
        }
    }

    public override void _Process(double delta)
    {
        if (SceneLoader.IsLoading)
        {
            SceneLoader.Poll(GetTree());
            return;
        }

        RenderUpdate();
    }

    public static void ClearCurrent() => _current = null;

    public static void ResetSession() => GameSceneNavigator.ResetSession(HasCurrent ? Current : null);

    public void ToggleDebugCollision()
    {
        DebugCollision = !DebugCollision;
        if (Room.HasCurrent)
            Room.Current.ToggleDebugCollision();
    }

    public void PhysicsStep()
    {
        InPhysicsStep = true;
        DeferNativeTransforms = PhysicsTickRate > GameSpeedDefault;
        try
        {
            bool wasInsideTree = IsInsideTree();
            if (!LanSession.IsActive)
            {
                Hotkeys.Update(this);
                if (SceneLoader.IsLoading) return;
            }

            if (wasInsideTree && !IsInsideTree()) return;

            EarlyUpdate();
            if (wasInsideTree && !IsInsideTree()) return;
            LateUpdate();
        }
        finally
        {
            InPhysicsStep = false;
            DeferNativeTransforms = false;
            FlushTransformsIfImmediate();
        }
    }

    public void RenderUpdate()
    {
        WindowManager.PollWindowState();
        if (PlatformInfo.IsMobilePlatform)
            WindowManager.RefreshSafeArea();
        RenderFrameCounter++;
        if (Room.HasCurrent)
            Room.Current.SyncRenderState();
        FadeLayer.Current?.ApplyState();
        Parallax.UpdateAllRuntime(this);
        if (Room.HasCurrent)
            Room.Current.Water?.SyncRenderVisuals();
        Stage.GuiHud?.UpdateHudLayout();
        StageDirector.Current?.UpdatePaletteVisuals();
    }

    /// <summary>
    ///     Transitions the game state and updates stopped or restored room objects and animated nodes.
    /// </summary>
    public void SetState(GameState state)
    {
        if (State == state) return;

        GameState previous = State;
        State = state;
        if (!Room.HasCurrent) return;

        if (state == GameState.Normal)
        {
            Room.Current.RestoreStoppedObjects();
        }
        else if (previous > state)
        {
            Room.Current.RestoreStoppedObjects();
            Room.Current.StopObjects();
        }
        else
        {
            Room.Current.StopObjects();
        }

        Room.Current.UpdateAnimatedNodesState();
    }

    public bool TryPause()
    {
        if (!CanPause) return false;
        PauseMenu = Room.Current.SpawnObject<GuiPause>(Catalog.PausePrefab, 0, 0);
        return true;
    }

    public void EarlyUpdate()
    {
        if (RoomSpawner.IsLoadingRoom) return;

        Room? room = Room.HasCurrent ? Room.Current : null;
        bool wasInsideTree = IsInsideTree();

        _clock.BeginStep();

        room?.EarlyUpdatePre();
        if (wasInsideTree && !IsInsideTree()) return;
        room?.EnsureRoomStartCull();

        Input.Update(AdvanceBaseStep);
        if (AdvanceBaseStep)
            Fade.Update(this);
        if (wasInsideTree && !IsInsideTree()) return;

        GameHotkeyController.PollPauseInput(this);

        room?.UpdateAnimatedNodesState();
        UpdateRoomObjectStates(room);

        if (State != GameState.StopAll)
            AdvanceSimulationCounters(room);

        room?.EarlyUpdatePost();
    }

    public void LateUpdate()
    {
        if (RoomSpawner.IsLoadingRoom) return;

        Room? room = Room.HasCurrent ? Room.Current : null;

        room?.LateUpdatePre();
        if (AdvanceBaseStep)
            Audio?.Update();
        room?.UpdateViews();

        if (State != GameState.StopAll)
        {
            if (Session.UpdateRewards(AdvanceBaseStep))
                Audio?.PlayJingle(Catalog.ExtraLifeBgm);

            if (AdvanceBaseStep)
                Stage.AdvanceBackgroundScroll();

            Deformation.Update(StepScale);
        }

        room?.LateUpdatePost();

        if (room is not null && Deformation.Count > 0)
            Deformation.UpdatePasses(room.GetLocalView());
    }

    public void RegisterAudio(AudioSystem audio)
    {
        Audio = audio;
        SyncAudioVolumes();
    }

    /// <summary>
    ///     Applies the current <see cref="Settings.MusicVolume" /> and <see cref="Settings.SfxVolume" />
    ///     to the active <see cref="AudioSystem" />.
    /// </summary>
    public void SyncAudioVolumes()
    {
        if (Audio is null) return;
        Audio.MusicVolume = Settings.MusicVolume;
        Audio.SfxVolume = Settings.SfxVolume;
    }

    public void UnregisterAudio(AudioSystem audio)
    {
        if (Audio != audio) return;
        Audio = null;
    }

    public void SetGameSpeed(int speed)
    {
        Engine.PhysicsTicksPerSecond = _clock.SetGameSpeed(speed);
        FlushTransformsIfImmediate();
    }

    public void SetPhysicsTickRate(int rate)
    {
        Engine.PhysicsTicksPerSecond = _clock.SetPhysicsTickRate(rate);
        FlushTransformsIfImmediate();
    }

    /// <summary>
    ///     Configures split-screen rendering for the specified screen count and updates the active room layout.
    /// </summary>
    public void ConfigureSplitScreen(int screenCount)
    {
        ScreenCount = Math.Clamp(screenCount, 1, Room.PlayerMaxCount);
        if (Room.HasCurrent)
            Room.Current.ConfigureSplitScreen(ScreenCount);
    }

    public bool IsBgmPlaying(int channel = 0) => Audio?.IsBgmPlaying(channel) ?? false;

    /// <summary>
    ///     Clears per-level state in the active room and current session.
    /// </summary>
    public void ClearLevelData()
    {
        if (Room.HasCurrent)
            Room.Current.ClearLevelData();

        Session.ClearLevelData();
    }

    /// <summary>
    ///     Clears all level, giant-ring, clock, and session state, optionally clearing transition data.
    /// </summary>
    public void ClearLevelDataAll(bool clearTransitionData = true)
    {
        AllowPause = false;
        GiantRings.Clear();
        _clock.ResetAll();
        Session.ClearLevelDataAll(clearTransitionData);

        if (Room.HasCurrent)
            Room.Current.ClearLevelData();
    }

    /// <summary>
    ///     Resets per-room state (stage metadata, palettes, deformation, fade, and clock) on room entry.
    /// </summary>
    public void ResetPerRoomState()
    {
        PauseMenu = null;
        Stage.Reset();
        Palette.Clear();
        Deformation.Reset();
        GiantRings.ClearInstances();
        _clock.ResetPerRoom(GiantRings.EntryPosition is null && Session.Checkpoint is null);
        Fade.Cancel();
    }

    public void ClearBackgrounds()
    {
        if (Room.HasCurrent)
            Room.Current.ClearBackgrounds();

        Stage.ResetBackgroundScroll();
    }

    public void RestartRoom() => GameSceneNavigator.RestartRoom(this);

    public void ChangeScene(string? path, bool preserveSession = true) =>
        GameSceneNavigator.ChangeScene(this, path, preserveSession);

    public void RestartGame() => GameSceneNavigator.RestartGame(this);

    public void LoadData(int slot) => GameSessionManager.LoadData(this, slot);
    public void SaveData(int slot) => GameSessionManager.SaveData(this, slot);
    public void SaveSettings() => GameSessionManager.SaveSettings(this);

    public void GoToLevelSelect() => GameSceneNavigator.GoToLevelSelect(this);

    public void GoToDevMenu() => GameSceneNavigator.GoToDevMenu(this);

    private void FlushTransformsIfImmediate()
    {
        if (PhysicsTickRate <= GameSpeedDefault && Room.HasCurrent)
            Room.Current.FlushDirtyTransforms();
    }

    private GameCatalog LoadCatalog()
    {
        if (string.IsNullOrEmpty(CatalogPath)) return new GameCatalog();

        GameCatalog? loaded = GD.Load<GameCatalog>(CatalogPath);
        if (loaded is not null) return loaded;

        GD.PushError($"Failed to load GameCatalog at '{CatalogPath}'.");
        return new GameCatalog();
    }

    private void UpdateRoomObjectStates(Room? room)
    {
        if (room is null) return;

        if (State == GameState.Normal)
        {
            room.RestoreStoppedObjects();
            room.RefreshCullingViews();
            room.ActivateCullingRegions();
            room.CullObjects();
        }
        else
        {
            room.StopObjects();
        }
    }

    private void AdvanceSimulationCounters(Room? room)
    {
        if (!_clock.AdvanceSimulation()) return;

        room?.UpdateAnimators();
        Palette.Update();
    }

    private void OnResolutionChanged()
    {
        if (LanSession.IsActive) return;

        ConfigureSplitScreen(ScreenCount);
        if (Room.HasCurrent)
            Room.Current.InvalidateCulling();
        Parallax.InvalidateCameraMetricsCache();
    }
}
