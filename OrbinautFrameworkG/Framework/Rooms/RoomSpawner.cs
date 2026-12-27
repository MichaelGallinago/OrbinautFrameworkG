using Framework.Audio;
using Framework.Background;
using Framework.Camera;
using Framework.Culling;
using Framework.Fade;
using Framework.GameObjects;
using Framework.Input;
using Framework.Network;
using Framework.Objects.Gui;
using Framework.Objects.PlayerSpawn;
using Framework.Rooms.StageDirectors;
using Framework.Save;
using Framework.Utilities;
using Godot;
using ZLinq;

namespace Framework.Rooms;

public static class RoomSpawner
{
    private const string DefaultRoomName = "Room";
    private const string AudioSystemNodeName = "AudioSystem";
    private const string ViewBaseName = "View";
    private const string FadeLayerNodeName = "FadeLayer";
    private const string VirtualControlsNodeName = "VirtualControls";

    public static bool IsLoadingRoom { get; set; }
    public static bool IsPopulating { get; private set; }

    public static void PopulateRoom(Node roomRoot)
    {
        IsPopulating = true;
        try
        {
            Room room = roomRoot as Room ??
                        roomRoot.FindDirectChild<Room>() ??
                        (Room.HasCurrent ? Room.Current : null) ??
                        new Room();
            if (room.GetParent() is null && room != roomRoot)
            {
                room.Name = DefaultRoomName;
                roomRoot.AddChild(room);
            }

            if (roomRoot is not Room { GameSystemsEnsured: true })
                EnsureGameSystems(roomRoot, room);

            if (LanSession.IsActive)
            {
                room.LocalPlayerIndex = LanSession.LocalPlayerIndex;
                room.ConfigureLanScreens(LanSession.LocalPlayerIndex, LanSession.PlayerCount);
            }

            BackgroundRoot.EnsureBuilt(roomRoot);
            ApplyBackgroundColour(room);

            StageDirector.Current?.SpawnGui();

            Game game = Game.Current;
            game.AllowPause = false;
            if (game.GiantRings.EntryPosition is null && game.Session.Checkpoint is null)
                game.FrameCounter = 0;

            SpawnPlayers(roomRoot, game, room);

            RegisterExistingGameObjects(roomRoot, room);

            room.NotifyRoomStart();

            Node targetParent = ResolveSystemContainer(roomRoot) ?? roomRoot;
            targetParent.FindDirectChild<FadeLayer>()?.ApplyState();

            if (Game.PendingGuiSaveRemainingTicks <= 0) return;

            GuiSave saveIcon = room.SpawnObject<GuiSave>(game.Catalog.SavePrefab, 0, 0);
            saveIcon.Timer = GuiSave.TotalLifetimeTicks - Game.PendingGuiSaveRemainingTicks;

            Game.PendingGuiSaveRemainingTicks = 0;
        }
        finally
        {
            IsPopulating = false;
            IsLoadingRoom = false;
        }
    }

    public static void EnsureGameSystems(Room room) => EnsureGameSystems(room, room);

    /// <summary>
    ///     Ensures that all required object pools exist in the room hierarchy.
    /// </summary>
    public static void EnsureObjectPools(Room room) => room.WarmUpPools();

    private static void EnsureGameSystems(Node roomRoot, Room room)
    {
        Node targetParent = ResolveSystemContainer(roomRoot) ?? roomRoot;

        Game game = ResolveOrInitializeGame(targetParent);
        RestoreOrResetSession(game);
        ConfigureLanSession(game, room);

        if (game.DebugCollision && Room.HasCurrent)
            Room.Current.EnsureDebugOverlay();

        EnsureAudioSystem(game, targetParent);
        EnsureViews(game, targetParent);
        EnsureFadeLayer(game, targetParent);
        EnsureVirtualControls(game, targetParent);
        EnsureObjectPools(room);
    }

    private static Game ResolveOrInitializeGame(Node targetParent)
    {
        if (Game.HasCurrent)
            return Game.Current;

        Game? existingGame = targetParent.FindDirectChild<Game>();
        Game game = existingGame ?? throw new InvalidOperationException("Game autoload is not initialised.");

        GameSetup.EnsureInitialized(game);
        GameSetup.ApplyTo(game);
        return game;
    }

    private static void RestoreOrResetSession(Game game)
    {
        SessionSnapshot? session = Game.LastSession;
        if (session is not null)
        {
            session.RestoreTo(game);
            Game.LastSession = null;
            return;
        }

        game.ClearLevelDataAll();
        GameSetup.ApplyTo(game);
        game.Input.ResetAll();
    }

    private static void ConfigureLanSession(Game game, Room room)
    {
        if (!LanSession.IsActive) return;

        room.LocalPlayerIndex = LanSession.LocalPlayerIndex;
        game.Session.PlayerMain = LanSession.GetSlotCharacter(0);
        game.Session.PlayerCpu = LanSession.GetSlotCharacter(1);
        GameRandom.SetSeed(LanSession.RandomSeed);
        game.SetPhysicsTickRate(LanSession.HostTickRate);
        LanLockstep.Start(game);
    }

    private static void EnsureAudioSystem(Game game, Node targetParent)
    {
        if (targetParent.FindDirectChild<AudioSystem>() is not null) return;

        PackedScene audioPrefab = game.Catalog.AudioPrefab;
        AudioSystem audio = audioPrefab.Instantiate<AudioSystem>();
        audio.Name = AudioSystemNodeName;
        targetParent.AddChild(audio);
        targetParent.MoveChild(audio, 0);
    }

    private static void EnsureViews(Game game, Node targetParent)
    {
        int viewCount = LanSession.IsActive
            ? Math.Clamp(LanSession.PlayerCount, 1, CullingConstants.ViewCount)
            : Math.Clamp(game.ScreenCount, 1, CullingConstants.ViewCount);

        PackedScene viewPrefab = game.Catalog.ViewPrefab;

        for (var i = 0; i < viewCount; i++)
        {
            if (HasViewWithIndex(targetParent, i)) continue;

            View view = viewPrefab.Instantiate<View>();
            view.Name = i == 0 ? ViewBaseName : $"{ViewBaseName}{i}";
            view.Index = i;
            view.Visible = true;
            targetParent.AddChild(view);
            targetParent.MoveChild(view, 1 + i);
        }
    }

    private static void EnsureFadeLayer(Game game, Node targetParent)
    {
        if (targetParent.FindDirectChild<FadeLayer>() is not null) return;
        FadeLayer fadeLayer = game.Catalog.FadeLayerPrefab.Instantiate<FadeLayer>();
        fadeLayer.Name = FadeLayerNodeName;
        targetParent.AddChild(fadeLayer);
    }

    private static void EnsureVirtualControls(Game game, Node targetParent)
    {
        if (targetParent.FindDirectChild<VirtualControls>() is not null) return;
        VirtualControls virtualControls = game.Catalog.VirtualControlsPrefab.Instantiate<VirtualControls>();
        virtualControls.Name = VirtualControlsNodeName;
        targetParent.AddChild(virtualControls);
    }

    private static Node? ResolveSystemContainer(Node roomRoot) => (roomRoot as Room)?.SystemContainer;

    private static bool HasViewWithIndex(Node parent, int index)
    {
        int count = parent.GetChildCount();
        for (var i = 0; i < count; i++)
            if (parent.GetChild(i) is View view && view.Index == index)
                return true;

        return false;
    }

    private static void ApplyBackgroundColour(Room room)
    {
        if (room.BackgroundColour.A > 0f)
            RenderingServer.SetDefaultClearColor(room.BackgroundColour);
    }

    private static void RegisterExistingGameObjects(Node node, Room room)
    {
        foreach (IGameObject gameObject in node.DescendantsAndSelf().OfType<IGameObject>())
            if (gameObject.IsAlive)
                room.RegisterObject(gameObject);
    }

    private static void SpawnPlayers(Node roomRoot, Game game, Room room)
    {
        List<PlayerSpawnNode> spawners = [];
        List<PlayerSpawnDebug> debugSpawners = [];
        CollectSpawners(roomRoot, spawners, debugSpawners);

        foreach (PlayerSpawnNode spawner in spawners)
        {
            spawner.Spawn(game, room);
            spawner.QueueFree();
        }

        foreach (PlayerSpawnDebug debug in debugSpawners)
        {
            if (game.DevMode)
                debug.Apply(game, room);
            debug.QueueFree();
        }
    }

    private static void CollectSpawners(
        Node root, List<PlayerSpawnNode> spawners, List<PlayerSpawnDebug> debugSpawners)
    {
        Stack<Node> stack = [];
        stack.Push(root);

        while (stack.Count > 0)
        {
            Node current = stack.Pop();
            int count = current.GetChildCount();
            for (int i = count - 1; i >= 0; i--)
            {
                Node child = current.GetChild(i);
                switch (child)
                {
                    case PlayerSpawnNode spawner:
                        spawners.Add(spawner);
                        break;
                    case PlayerSpawnDebug debug:
                        debugSpawners.Add(debug);
                        break;
                    default:
                    {
                        if (child.GetChildCount() > 0 && child is not IGameObject)
                            stack.Push(child);
                        break;
                    }
                }
            }
        }
    }
}
