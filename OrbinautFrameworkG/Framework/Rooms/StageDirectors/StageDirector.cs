using System.Runtime.CompilerServices;
using Framework.Background;
using Framework.Camera;
using Framework.Core;
using Framework.Culling;
using Framework.GameObjects;
using Framework.Objects.Animals;
using Framework.Objects.Gui;
using Framework.Palette;
using Framework.Player.Enums;
using Framework.Social;
using Framework.Utilities;
using Godot;

namespace Framework.Rooms.StageDirectors;

[GameObject(GameState.StopAll)]
public partial class StageDirector : Node2D
{
    private const float DefaultEndBound = 65535f;
    private const float EndBoundLockMargin = 256f;
    private const float MinBoundSpeed = 2f;
    private const string DefaultZoneName = "TEMPLATE";
    private const string PlayerSonicIcon = "player_sonic";
    private const string PlayerTailsIcon = "player_tails";
    private const string PlayerKnucklesIcon = "player_knuckles";
    private const string PlayerAmyIcon = "player_amy";

    private float _endBound;

    [Export] private PackedScene _hudPrefab = null!;
    [Export] private PackedScene _titleCardPrefab = null!;

    public string ZoneName { get; protected set; } = DefaultZoneName;
    public int ActIndex { get; protected set; }
    public int ProgressFlag { get; protected set; }
    public AudioStream? BgmTrack { get; protected set; }
    public AnimalKind[] AnimalSet { get; protected set; } = [];

    public float EndBound
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _endBound;
        set
        {
            _endBound = value;
            if (Room.HasCurrent)
                Room.Current.EndBound = value;
        }
    }

    public PhysicsSet DefaultPhysics { get; protected set; } = PhysicsSet.S2;
    public string RoomIcon { get; protected set; } = string.Empty;

    public float[] CameraBoundSpeed { get; } = new float[CullingConstants.ViewCount];
    public float[] LeftBound { get; } = new float[CullingConstants.ViewCount];
    public float[] TopBound { get; } = new float[CullingConstants.ViewCount];
    public float[] RightBound { get; } = new float[CullingConstants.ViewCount];
    public float[] BottomBound { get; } = new float[CullingConstants.ViewCount];

    public static StageDirector? Current { get; private set; }
    public static ShaderMaterial? LevelPaletteMaterial => StageDirectorPalette.LevelPaletteMaterial;
    public static ShaderMaterial? ObjectPaletteMaterial => StageDirectorPalette.ObjectPaletteMaterial;
    public static ShaderMaterial? PlayerPaletteMaterial => StageDirectorPalette.PlayerPaletteMaterial;
    [Export(PropertyHint.File, "*.tscn")] public string? NextStageScene { get; protected set; }

    [Export] public Shader PaletteShader { get; set; } = null!;

    public virtual void OnRoomStart()
    {
        Game game = Game.Current;
        if (game.GiantRings.EntryPosition is not null)
        {
            game.GiantRings.EntryPosition = null;
            game.GiantRings.SavedState = null;
        }

        if (!Room.HasCurrent) return;

        for (var viewIndex = 0; viewIndex < CullingConstants.ViewCount; viewIndex++)
        {
            if (RightBound[viewIndex] <= 0)
                RightBound[viewIndex] = Room.Current.RoomWidth;
            if (BottomBound[viewIndex] <= 0)
                BottomBound[viewIndex] = Room.Current.RoomHeight;

            SyncViewBounds(viewIndex);
        }

        float defaultEnd = Room.HasCurrent && Room.Current.RoomWidth > 0 ? Room.Current.RoomWidth : DefaultEndBound;
        if (EndBound is <= 0 or DefaultEndBound)
            EndBound = defaultEnd;
    }

    public virtual void EarlyUpdatePost()
    {
        Game game = Game.Current;
        if (game.State == GameState.StopAll || !Room.HasCurrent) return;

        float endBound = _endBound;
        bool capsuleExists = endBound > 0 && Room.Current.Capsule is not null;

        for (var viewIndex = 0; viewIndex < CullingConstants.ViewCount; viewIndex++)
        {
            View? view = Room.Current.GetView(viewIndex);
            if (view is null || !view.Visible || !view.Data.AllowUpdates)
                continue;

            UpdateViewBounds(view, viewIndex, endBound, capsuleExists, game.StepScale);
        }
    }

    public override void _Ready()
    {
        Game game = Game.Current;

        DefaultPhysics = game.Rules.PlayerPhysics;
        float defaultEnd = Room.HasCurrent && Room.Current.RoomWidth > 0 ? Room.Current.RoomWidth : DefaultEndBound;
        EndBound = !Room.HasCurrent || Room.Current.EndBound <= 0 ? defaultEnd : Room.Current.EndBound;

        int roomWidth = Room.HasCurrent ? Room.Current.RoomWidth : 0;
        int roomHeight = Room.HasCurrent ? Room.Current.RoomHeight : 0;
        for (var viewIndex = 0; viewIndex < CullingConstants.ViewCount; viewIndex++)
        {
            CameraBoundSpeed[viewIndex] = 0;
            LeftBound[viewIndex] = 0;
            TopBound[viewIndex] = 0;
            RightBound[viewIndex] = roomWidth;
            BottomBound[viewIndex] = roomHeight;
        }

        OnStageSetup();

        if (game.Palette.HasEntry(PaletteSystem.MapPlayer))
            EnsurePlayerPaletteMaterial();

        if (Room.HasCurrent)
            for (var viewIndex = 0; viewIndex < CullingConstants.ViewCount; viewIndex++)
                SyncViewBounds(viewIndex);

        game.Stage.ZoneName = ZoneName;
        game.Stage.ActIndex = ActIndex;
        game.Stage.ProgressFlag = ProgressFlag;
        game.Stage.BgmTrack = BgmTrack;
        game.Stage.NextStageScene = NextStageScene;
        game.Stage.AnimalSet = AnimalSet;

        ApplyCheckpointBounds(game);

        if (!RoomSpawner.IsLoadingRoom)
            SpawnGui();

        if (BgmTrack is not null && game.Audio is not null)
            game.Audio.PlayBgm(BgmTrack);

        string characterIcon = game.Session.PlayerMain switch
        {
            PlayerCharacter.Tails => PlayerTailsIcon,
            PlayerCharacter.Knuckles => PlayerKnucklesIcon,
            PlayerCharacter.Amy => PlayerAmyIcon,
            _ => PlayerSonicIcon
        };
        int playerCount = Room.HasCurrent && Room.Current.PlayerCount > 0 ? Room.Current.PlayerCount : 1;
        DiscordRpcSystem.SetStage(ZoneName, ActIndex, RoomIcon, characterIcon, playerCount);
    }

    public override void _EnterTree()
    {
        EnterTreeCore();
        Current = this;
    }

    public override void _ExitTree()
    {
        if (Current == this)
        {
            Current = null;
            StageDirectorPalette.Reset();
        }

        if (Game.HasCurrent)
            Game.Current.Rules.PlayerPhysics = DefaultPhysics;

        ExitTreeCore();
    }

    public float GetBottomBound(int viewIndex) =>
        viewIndex >= 0 && viewIndex < BottomBound.Length ? BottomBound[viewIndex] : 0f;

    public void SpawnGui()
    {
        if (Room.HasCurrent)
        {
            if (Game.Current.Stage.GuiHud is null &&
                Room.Current.FindDirectChild<GuiHud>() is null)
                Room.Current.SpawnObject<GuiHud>(_hudPrefab, 0, 0);

            if (Room.Current.FindDirectChild<GuiTitleCard>() is null)
                Room.Current.SpawnObject<GuiTitleCard>(_titleCardPrefab, 0, 0);

            return;
        }

        Node? parent = GetParent();
        if (parent is null) return;

        SpawnGuiChild<GuiHud>(parent, _hudPrefab);
        SpawnGuiChild<GuiTitleCard>(parent, _titleCardPrefab);
    }

    public static Node? FindLayerNode(Node root, string name) => StageDirectorPalette.FindLayerNode(root, name);

    public void ApplyLevelPalette(string layerName) => StageDirectorPalette.ApplyLevelPalette(this, layerName);

    public void ApplyObjectPalette(string layerName) => StageDirectorPalette.ApplyObjectPalette(this, layerName);

    public void EnsurePlayerPaletteMaterial() => StageDirectorPalette.EnsurePlayerPaletteMaterial(PaletteShader);

    /// <summary>
    ///     Updates palette parameters and context masks for visual rendering.
    /// </summary>
    public void UpdatePaletteVisuals() => StageDirectorPalette.UpdateVisuals();

    /// <summary>
    ///     Override this method to set up your stage. Note that the progress flag count starts from 1, not 0.
    /// </summary>
    protected virtual void OnStageSetup()
    {
    }

    protected void SetupStage(
        string name,
        int actIndex,
        AudioStream? bgm,
        AnimalKind[] animals,
        int progressFlag,
        string roomIcon = "")
    {
        ZoneName = name;
        ActIndex = actIndex;
        BgmTrack = bgm;
        AnimalSet = animals;
        ProgressFlag = progressFlag;
        if (!string.IsNullOrEmpty(roomIcon))
            RoomIcon = roomIcon;
    }

    protected Parallax? ConvertBackground(
        string layerName,
        float factorX,
        float factorY,
        float scrollX,
        float scrollY,
        float frameDuration)
    {
        Node? roomRoot = Room.HasCurrent ? Room.Current : null;
        if (roomRoot is null) return null;

        Parallax? parallax = BackgroundRoot.Find(roomRoot)?.GetParallax(layerName);
        if (parallax is null) return null;

        parallax.SetFactors(factorX, factorY);
        parallax.EnableScroll(scrollX, scrollY);
        if (frameDuration > 0f) parallax.EnableAnimation(frameDuration);
        return parallax;
    }

    protected Parallax? ConvertBackgroundScaled(
        string layerName,
        float factorX,
        float factorY,
        float scrollX,
        float scrollY,
        float lineFactorX,
        float lineHeight,
        float scaleTargetY,
        float frameDuration)
    {
        Parallax? parallax = ConvertBackground(
            layerName, factorX, factorY, scrollX, scrollY, frameDuration);
        if (parallax is null) return null;

        if (!float.IsNaN(lineHeight) && (lineHeight >= 0f || scaleTargetY >= 0f))
            parallax.ConfigureScaled(lineFactorX, lineHeight, scaleTargetY);

        return parallax;
    }

    private void UpdateViewBounds(View view, int viewIndex, float endBound, bool capsuleExists, float stepScale)
    {
        ViewData data = view.Data;
        float viewX = view.FinalX;
        float viewY = view.FinalY;
        int viewWidth = view.Width;
        int viewHeight = view.Height;

        if (endBound > 0)
            ApplyEndBoundLock(viewIndex, viewX, viewWidth, endBound, capsuleExists);

        float left = LeftBound[viewIndex];
        float right = RightBound[viewIndex];
        float top = TopBound[viewIndex];
        float bottom = BottomBound[viewIndex];
        float boundSpeed = CameraBoundSpeed[viewIndex];

        if (boundSpeed >= Room.ActTransitionBoundSpeed || data.CameraBoundSpeed >= Room.ActTransitionBoundSpeed)
        {
            data.LeftBound = left;
            data.RightBound = right;
            data.TopBound = top;
            data.BottomBound = bottom;
            CameraBoundSpeed[viewIndex] = MinBoundSpeed;
            data.CameraBoundSpeed = 0;
            return;
        }

        if (boundSpeed < MinBoundSpeed)
        {
            boundSpeed = MinBoundSpeed;
            CameraBoundSpeed[viewIndex] = MinBoundSpeed;
        }

        float speed = boundSpeed * stepScale;
        data.LeftBound = StepMinBound(data.LeftBound, left, viewX, speed);
        data.RightBound = StepMaxBound(data.RightBound, right, viewX + viewWidth, speed);
        data.TopBound = StepMinBound(data.TopBound, top, viewY, speed);
        data.BottomBound = StepMaxBound(data.BottomBound, bottom, viewY + viewHeight, speed);
    }

    private void ApplyEndBoundLock(
        int viewIndex,
        float viewX,
        int viewWidth,
        float endBound,
        bool capsuleExists)
    {
        float leftEndBound = endBound - viewWidth - EndBoundLockMargin;
        if (viewX >= leftEndBound + EndBoundLockMargin)
            LeftBound[viewIndex] = leftEndBound + EndBoundLockMargin;
        else if (viewX >= leftEndBound)
            if (capsuleExists && LeftBound[viewIndex] < viewX)
                LeftBound[viewIndex] = viewX;
            else if (LeftBound[viewIndex] < leftEndBound)
                LeftBound[viewIndex] = leftEndBound;

        if (RightBound[viewIndex] > endBound)
            RightBound[viewIndex] = endBound;
    }

    private void ApplyCheckpointBounds(Game game)
    {
        if (game.GiantRings.EntryPosition is null && game.Session.Checkpoint is null) return;

        CheckpointData? checkpoint = game.GiantRings.EntryPosition is not null
            ? game.GiantRings.SavedState ?? game.Session.Checkpoint
            : game.Session.Checkpoint;
        if (!checkpoint.HasValue) return;

        CheckpointData validCheckpoint = checkpoint.Value;
        game.FrameCounter = validCheckpoint.FrameCounter;
        for (var viewIndex = 0; viewIndex < CullingConstants.ViewCount; viewIndex++)
        {
            TopBound[viewIndex] = validCheckpoint.TopBound;
            BottomBound[viewIndex] = validCheckpoint.BottomBound;
            LeftBound[viewIndex] = validCheckpoint.LeftBound;
            RightBound[viewIndex] = validCheckpoint.RightBound;
            SyncViewBounds(viewIndex);
        }
    }

    private void SyncViewBounds(int viewIndex)
    {
        View? view = Room.HasCurrent ? Room.Current.GetView(viewIndex) : null;
        if (view is null) return;

        view.Data.LeftBound = LeftBound[viewIndex];
        view.Data.TopBound = TopBound[viewIndex];
        view.Data.RightBound = RightBound[viewIndex];
        view.Data.BottomBound = BottomBound[viewIndex];
    }

    private static void SpawnGuiChild<T>(Node parent, PackedScene? prefab) where T : Node
    {
        if (prefab is null || parent.FindDirectChild<T>() is not null) return;

        T child = prefab.Instantiate<T>();
        RoomPoolManager.AddSpawnedChild(parent, child);
    }

    private static float StepMinBound(float current, float target, float viewMin, float speed)
    {
        if (current < target)
            return viewMin >= target
                ? target
                : Math.Min(Math.Max(viewMin, current) + speed, target);

        return current > target ? Math.Max(target, current - speed) : current;
    }

    private static float StepMaxBound(float current, float target, float viewMax, float speed)
    {
        if (current < target) return Math.Min(current + speed, target);

        if (current > target)
            return viewMax <= target
                ? target
                : Math.Max(target, Math.Min(current, viewMax) - speed);

        return current;
    }
}
