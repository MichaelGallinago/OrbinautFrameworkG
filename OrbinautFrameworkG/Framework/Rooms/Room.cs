using System.Runtime.CompilerServices;
using Framework.Camera;
using Framework.Collision;
using Framework.Core;
using Framework.Culling;
using Framework.GameObjects;
using Framework.Network;
using Framework.Objects;
using Framework.Objects.Capsule;
using Framework.Objects.SignPost;
using Framework.Objects.Transition;
using Framework.Objects.Water;
using Framework.Player;
using Framework.Player.Enums;
using Framework.Utilities;
using Framework.Window;
using Godot;

namespace Framework.Rooms;

public sealed partial class Room : Node2D
{
    public const int PlayerMaxCount = 8;
    public const int CameraHorizontalBuffer = 8;
    public const int ActTransitionBoundSpeed = 65535;
    private const int DebugOverlayZIndex = 4096;
    private const string DebugOverlayNodeName = "DebugCollisionOverlay";

    private static readonly StringName MainCollisionLayerName = "Collision_Main";
    private static readonly StringName PathACollisionLayerName = "Collision_A";
    private static readonly StringName PathBCollisionLayerName = "Collision_B";
    private static readonly StringName TypeCollisionLayerName = "Collision_Type";

    private static Room? _current;

    private readonly RoomCullingController _culling = new();
    private readonly PlayerNode[] _players = new PlayerNode[PlayerMaxCount];
    private readonly RoomPoolManager _pools = new();
    private readonly RoomObjectRegistry _registry;
    private readonly View?[] _views = new View?[CullingConstants.ViewCount];
    private bool _animatedNodesPaused;
    private DebugCollisionOverlay? _debugOverlay;
    private bool _horizontalOverscan;
    private TileMapLayer? _lastMain;
    private TileMapLayer? _lastPathA;
    private TileMapLayer? _lastPathB;
    private TileMapLayer? _lastType;
    private TileQuery? _tileQuery;

    public Room()
    {
        _registry = new RoomObjectRegistry(_culling);
    }

    public static Room Current
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get
        {
            if (_current is not null) return _current;
            if (Engine.GetMainLoop() is not SceneTree { CurrentScene: Room room })
                throw new InvalidOperationException("No active Room found.");

            _current = room;
            return room;
        }
        set => _current = value;
    }

    public static bool HasCurrent => _current is not null || Engine.GetMainLoop() is SceneTree { CurrentScene: Room };

    public TileMapLayer?[] TileMaps { get; } = new TileMapLayer?[(int)CollisionLayer.PathB + 1];
    public TileMapLayer? TypeMap { get; private set; }

    /// <summary>
    ///     Lazily rebuilt tile query for the room's collision and type tile maps;
    ///     invalidates automatically when any layer reference changes.
    /// </summary>
    public TileQuery? TileQuery
    {
        get
        {
            TileMapLayer? main = TileMaps[(int)CollisionLayer.Main];
            TileMapLayer? pathA = TileMaps[(int)CollisionLayer.PathA];
            TileMapLayer? pathB = TileMaps[(int)CollisionLayer.PathB];
            TileMapLayer? type = TypeMap;

            if ((_tileQuery is not null && _lastMain == main && _lastPathA == pathA && _lastPathB == pathB &&
                 _lastType == type) || (main is null && type is null)) return _tileQuery;

            CacheTileMaps(main, pathA, pathB, type);
            _tileQuery = CreateTileQuery();

            return _tileQuery;
        }
        set
        {
            _tileQuery = value;
            CacheTileMaps(TileMaps[(int)CollisionLayer.Main], TileMaps[(int)CollisionLayer.PathA],
                TileMaps[(int)CollisionLayer.PathB], TypeMap);
        }
    }

    public int PlayerCount { get; private set; }

    /// <summary>
    ///     Currently registered players in this room, returned as a non-allocating span.
    /// </summary>
    public ReadOnlySpan<PlayerNode> Players => _players.AsSpan(0, PlayerCount);

    public int LocalPlayerIndex { get; set; }
    public int ObjectCount => _registry.ObjectCount;
    public int ActiveObjectCount => _registry.ActiveObjectCount;

    public float? WaterLevel { get; set; }
    public WaterNode? Water { get; set; }

    public bool HasWaterFlash
    {
        get => _registry.HasWaterFlash;
        private set => _registry.HasWaterFlash = value;
    }

    public float EndBound { get; set; }
    public SignPostNode? SignPost => _registry.SignPost;

    public TransitionSave? TransitionSave
    {
        get => _registry.TransitionSave;
        set => _registry.TransitionSave = value;
    }

    public bool IsTransitioning => TransitionSave is not null;
    public CapsuleNode? Capsule => _registry.Capsule;

    public bool GameSystemsEnsured { get; private set; }

    /// <summary>
    ///     Whether views in this room render with horizontal overscan margins; propagates changes to all registered views.
    /// </summary>
    public bool HorizontalOverscan
    {
        get => _horizontalOverscan;
        set
        {
            if (_horizontalOverscan == value) return;
            _horizontalOverscan = value;
            for (var i = 0; i < CullingConstants.ViewCount; i++)
                _views[i]?.OverscanEnabled = value;
        }
    }

    [Export]
    public int RoomWidth
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            this.QueueRedrawInEditor();
        }
    }

    [Export]
    public int RoomHeight
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            this.QueueRedrawInEditor();
        }
    }

    [Export] public Color BackgroundColour { get; set; } = new(0f, 0f, 0f, 0f);
    [Export] public Node? SystemContainer { get; set; }
    [Export] public Node? ObjectsContainer { get; set; }
    [Export] public DebugSpawnResource? DebugSpawnObjects { get; set; }
    [Export] public PoolEntry[] Pools { get; set; } = [];

    /// <summary>
    ///     Background and foreground animated sprite layers paused or resumed with game state.
    /// </summary>
    [Export]
    public CanvasItem[] AnimatedLayers { get; set; } = [];

    public override void _EnterTree()
    {
#if TOOLS
        if (EngineState.IsEditor)
        {
            QueueRedraw();
            return;
        }
#endif
        Current = this;
        ResolveCollisionLayers();
        RoomSpawner.IsLoadingRoom = true;
        RoomSpawner.EnsureGameSystems(this);
        GameSystemsEnsured = true;

        _culling.ResetForRoomEnter();

        if (Game.HasCurrent)
            Game.Current.ResetPerRoomState();
    }

    public override void _ExitTree()
    {
#if TOOLS
        if (EngineState.IsEditor) return;
#endif
        if (Current != this) return;

        if (_debugOverlay is not null && IsInstanceValid(_debugOverlay))
        {
            _debugOverlay.QueueFree();
            _debugOverlay = null;
        }

        _pools.Reset();
        _registry.ClearDirtyTransforms();
        _animatedNodesPaused = false;
        _current = null;
    }

    public override void _Ready()
    {
#if TOOLS
        if (EngineState.IsEditor)
        {
            QueueRedraw();
            return;
        }
#endif
        RoomSpawner.PopulateRoom(this);
    }

    public Node ResolveObjectsParent() => ObjectsContainer ?? this;

    public static void ClearCurrent() => _current = null;

    public ObjectPool? GetPool<T>() where T : Node2D, IPoolable => _pools.GetPool<T>();

    public void WarmUpPools() => _pools.WarmUpPools(this);

    public void RegisterObject(IGameObject gameObject)
    {
        GameState state = Game.HasCurrent ? Game.Current.State : GameState.Normal;
        _registry.Register(gameObject, state);
    }

    public void UnregisterObject(IGameObject gameObject) => _registry.Unregister(gameObject);

    public void ActivateObject(IGameObject gameObject)
    {
        GameState state = Game.HasCurrent ? Game.Current.State : GameState.Normal;
        _registry.Activate(gameObject, state);
    }

    public void DeactivateObject(IGameObject gameObject) => _registry.Deactivate(gameObject);
    public void RefreshSolidStatus(IGameObject gameObject) => _registry.RefreshSolidStatus(gameObject);
    public void RefreshAnimatorStatus(IGameObject gameObject) => _registry.RefreshAnimatorStatus(gameObject);
    public IGameObject GetObject(int index) => _registry.GetObject(index);
    public IGameObject GetActiveObject(int index) => _registry.GetActiveObject(index);
    public List<IGameObject> GetObjects() => _registry.GetObjects();

    public void RegisterPlayer(PlayerNode player)
    {
        if (PlayerCount >= PlayerMaxCount) return;

        _players[PlayerCount] = player;
        PlayerCount++;
    }

    public void UnregisterPlayer(PlayerNode player)
    {
        int found = -1;
        for (var i = 0; i < PlayerCount; i++)
        {
            if (_players[i] != player) continue;

            found = i;
            break;
        }

        if (found < 0) return;

        for (int i = found; i < PlayerCount - 1; i++)
        {
            PlayerNode shifted = _players[i + 1];
            _players[i] = shifted;
            if (!LanSession.IsActive)
                shifted.PlayerIndex = i;
        }

        Array.Clear(_players, PlayerCount - 1, 1);
        PlayerCount--;
    }

    public PlayerNode? GetPlayer(int index) => (uint)index >= (uint)PlayerCount ? null : _players[index];

    public void ResetPlayers()
    {
        Array.Clear(_players, 0, PlayerMaxCount);
        PlayerCount = 0;
    }

    public PlayerNode? SpawnPlayer(float x, float y, PlayerCharacter playerType) =>
        RoomPoolManager.SpawnPlayer(this, x, y, playerType);

    public void RegisterView(View view)
    {
        if (view.Index is < 0 or >= CullingConstants.ViewCount) return;

        _views[view.Index] = view;
        if (_horizontalOverscan)
            view.OverscanEnabled = true;

        if (LanSession.IsActive)
        {
            if (view.Index < LanSession.PlayerCount)
            {
                view.RenderEnabled = view.Index == LocalPlayerIndex;
                (int lanWidth, int lanHeight) = LanSession.GetSlotViewSizeVector(view.Index);
                view.Edit(lanWidth, lanHeight, lanWidth, lanHeight, 0, 0);
                view.Visible = true;
            }
            else
            {
                view.RenderEnabled = false;
                view.Visible = false;
            }

            return;
        }

        int screenCount = Game.HasCurrent ? Game.Current.ScreenCount : 1;
        if (view.Index != 0
            || screenCount > 1
            || view.Width != AspectRatio.ReferenceResolution.X
            || view.Height != AspectRatio.ReferenceResolution.Y) return;
        Vector2I size = WindowManager.Resolution;
        view.Edit(size.X, size.Y, size.X, size.Y, 0, 0);
    }

    public void UnregisterView(View view)
    {
        for (var i = 0; i < CullingConstants.ViewCount; i++)
        {
            if (_views[i] != view) continue;

            _views[i] = null;
            return;
        }
    }

    /// <summary>
    ///     Configures split-screen viewports for the room's registered views.
    /// </summary>
    public void ConfigureSplitScreen(int screenCount) => GameViewportManager.ConfigureSplitScreen(_views, screenCount);

    /// <summary>
    ///     Configures individual full-screen rendering and synchronised view sizes for an active LAN session.
    /// </summary>
    public void ConfigureLanScreens(int localPlayerIndex, int playerCount) =>
        GameViewportManager.ConfigureLanScreens(_views, localPlayerIndex, playerCount);

    /// <summary>
    ///     Updates a synchronised LAN view's logical dimensions and camera position when changed.
    /// </summary>
    /// <returns><c>true</c> if the view size changed; otherwise, <c>false</c>.</returns>
    public bool UpdateLanViewSize(int playerIndex, int width, int height)
    {
        View? view = GetView(playerIndex);
        if (view is null || !view.Visible ||
            (view.Width == width && view.Height == height && view.PortWidth == width && view.PortHeight == height))
            return false;

        view.Edit(width, height, width, height, 0, 0);
        view.SetCameraPosition();
        return true;
    }

    public void ClearLevelData()
    {
        EndBound = 0f;
        WaterLevel = null;
        Water = null;
        _registry.ClearLevelData();
    }

    public void ClearBackgrounds() => _registry.ClearBackgrounds();
    public void InvalidateCulling() => _culling.Invalidate(this, _views, _registry);
    public View? GetView(int index = 0) => (uint)index < CullingConstants.ViewCount ? _views[index] : null;
    public View? GetLocalView() => GetView(LocalPlayerIndex) ?? GetView();

    /// <summary>
    ///     Returns the local player's view from the current room, falling back to view 0, or <c>null</c> if no room is
    ///     active.
    /// </summary>
    public static View? GetCurrentLocalView() => HasCurrent ? Current.GetLocalView() : null;

    public void SetCullingView(int index, CullingView view) => _culling.SetCullingView(index, view);
    public CullingView GetCullingView(int index) => _culling.GetCullingView(index);

    public T SpawnObject<T>(float x, float y, int? zIndex = null) where T : Node2D, new() =>
        SpawnObject<T>(null, x, y, zIndex);

    public T SpawnObject<T>(PackedScene? prefab, float x, float y, int? zIndex = null) where T : Node2D, new() =>
        _pools.SpawnObject<T>(this, prefab, x, y, zIndex);

    public void SpawnInstance(Node2D instance, float x, float y, int? zIndex = null) =>
        RoomPoolManager.SpawnInstance(this, instance, x, y, zIndex);

    public void NotifyRoomStart()
    {
        RefreshAnimatedNodes();
        _registry.NotifyRoomStart();
    }

    public void UpdateAnimatedNodesState()
    {
        GameState state = Game.HasCurrent ? Game.Current.State : GameState.Normal;
        bool shouldPause = state == GameState.StopAll;
        if (shouldPause != _animatedNodesPaused)
            GameAnimatedNodes.ApplyState(AnimatedLayers, shouldPause, ref _animatedNodesPaused);
    }

    public void MarkTransformDirty(IGameObject gameObject) => _registry.MarkTransformDirty(gameObject);

    public void FlushDirtyTransforms()
    {
        _registry.FlushDirtyTransforms();
        for (var i = 0; i < CullingConstants.ViewCount; i++)
            _views[i]?.SyncRenderCameraPosition();
    }

    public void SyncRenderState()
    {
        FlushDirtyTransforms();
        _registry.SyncRenderState();
        RedrawDebugOverlayIfEnabled();
    }

    public void EarlyUpdatePre() => _registry.EarlyUpdatePre();
    public void EarlyUpdatePost() => _registry.EarlyUpdatePost();
    public void LateUpdatePre() => _registry.LateUpdatePre();
    public void LateUpdatePost() => _registry.LateUpdatePost();
    public void UpdateAnimators() => _registry.UpdateAnimators();

    public void UpdateViews()
    {
        GameState state = Game.HasCurrent ? Game.Current.State : GameState.Normal;
        for (var i = 0; i < CullingConstants.ViewCount; i++)
            _views[i]?.Update(state);
    }

    public void RefreshCullingViews() => _culling.RefreshViews(this, _views);
    public void EnsureRoomStartCull() => _culling.EnsureRoomStartCull(this, _views);
    public void CullObjects() => _culling.CullObjects();
    public void ActivateCullingRegions() => _culling.ActivateRegions(_registry);
    public void StopObjects() => _registry.StopObjects(Game.HasCurrent ? Game.Current.State : GameState.Normal);
    public void RestoreStoppedObjects() => _registry.RestoreStoppedObjects();

    public void ToggleDebugCollision()
    {
        EnsureDebugOverlay();
        _debugOverlay?.QueueRedraw();
    }

    public void EnsureDebugOverlay()
    {
        if (_debugOverlay is not null && IsInstanceValid(_debugOverlay)) return;

        _debugOverlay = new DebugCollisionOverlay
        {
            Name = DebugOverlayNodeName,
            TopLevel = true,
            ZIndex = DebugOverlayZIndex
        };
        AddChild(_debugOverlay);
    }

    public void RegisterCuller(Culler culler) => _culling.RegisterCuller(culler);
    public void UnregisterCuller(Culler culler) => _culling.UnregisterCuller(culler);

    private void CacheTileMaps(TileMapLayer? main, TileMapLayer? pathA, TileMapLayer? pathB, TileMapLayer? type)
    {
        _lastMain = main;
        _lastPathA = pathA;
        _lastPathB = pathB;
        _lastType = type;
    }

    private void ResolveCollisionLayers()
    {
        TileMaps[(int)CollisionLayer.Main] = CollisionUtils.FindCollisionLayer(this, MainCollisionLayerName);
        TileMaps[(int)CollisionLayer.PathA] = CollisionUtils.FindCollisionLayer(this, PathACollisionLayerName);
        TileMaps[(int)CollisionLayer.PathB] = CollisionUtils.FindCollisionLayer(this, PathBCollisionLayerName);
        TypeMap = CollisionUtils.FindCollisionLayer(this, TypeCollisionLayerName);

        _tileQuery = CreateTileQuery();
    }

    private TileQuery CreateTileQuery() => new(
        TileMaps[(int)CollisionLayer.Main],
        TileMaps[(int)CollisionLayer.PathA],
        TileMaps[(int)CollisionLayer.PathB],
        TypeMap,
        RoomWidth,
        RoomHeight,
        Game.HasCurrent ? Game.Current.Catalog.CollisionDatabase : null);

    private void RefreshAnimatedNodes()
    {
        GameState state = Game.HasCurrent ? Game.Current.State : GameState.Normal;
        GameAnimatedNodes.ApplyState(AnimatedLayers, state == GameState.StopAll, ref _animatedNodesPaused);
    }

    private void RedrawDebugOverlayIfEnabled()
    {
        if (!Game.HasCurrent || !Game.Current.DebugCollision) return;
        EnsureDebugOverlay();
        _debugOverlay?.QueueRedraw();
    }
}
