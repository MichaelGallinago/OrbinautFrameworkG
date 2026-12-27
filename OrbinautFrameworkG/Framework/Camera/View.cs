using Framework.Core;
using Framework.Culling;
using Framework.Network;
using Framework.Rooms;
using Framework.Window;
using Godot;
using ZLinq;

namespace Framework.Camera;

/// <summary>
///     A game view: owns a <see cref="SubViewport" />, its camera and the on-screen overlay.
///     Lifecycle and public API live here; camera simulation is in <c>ViewSimulation.cs</c>,
///     node and viewport management is in <c>ViewRendering.cs</c>.
/// </summary>
public sealed partial class View : Node
{
    private const int HorizontalBuffer = Room.CameraHorizontalBuffer;
    private const int DoubleHorizontalBuffer = HorizontalBuffer * 2;

    private bool _cullingViewDirty = true;
    private bool _exitingTree;

    public ViewData Data { get; set; } = new();
    public float FinalX { get; private set; }
    public float FinalY { get; private set; }
    public bool IsUsingViewport { get; private set; }
    public int ActiveHorizontalBuffer => IsUsingViewport ? HorizontalBuffer : 0;
    public Vector2 AppliedCameraPosition { get; private set; } = new(float.NaN, float.NaN);
    public Vector2 AppliedCameraZoom { get; private set; } = Vector2.One;
    public bool HasAppliedCameraPosition => !float.IsNaN(AppliedCameraPosition.X);

    [Export] public SubViewport Viewport { get; set; } = null!;
    [Export] public Node2D World { get; set; } = null!;
    [Export] public Camera2D CameraNode { get; set; } = null!;
    [Export] public Camera2D RootCamera { get; set; } = null!;
    [Export] public CanvasLayer? OverlayLayer { get; set; }
    [Export] public Sprite2D Overlay { get; set; } = null!;

    [Export]
    public int Index
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            Data.Index = value;
            RefreshViewportState();
        }
    }

    [Export] public int Width { get; set; } = AspectRatio.ReferenceResolution.X;
    [Export] public int Height { get; set; } = AspectRatio.ReferenceResolution.Y;
    [Export] public int PortWidth { get; set; } = AspectRatio.ReferenceResolution.X;
    [Export] public int PortHeight { get; set; } = AspectRatio.ReferenceResolution.Y;
    [Export] public Vector2I PortPosition { get; set; }

    [Export]
    public bool Visible
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            RefreshViewportState();
        }
    } = true;

    /// <summary>
    ///     Whether this view renders on screen.
    ///     When false, camera calculation and culling remain active without drawing to screen.
    /// </summary>
    [Export]
    public bool RenderEnabled
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            RefreshViewportState();
        }
    } = true;

    /// <summary>
    ///     Forces horizontal overscan rendering through the view's SubViewport when true.
    /// </summary>
    [Export]
    public bool OverscanEnabled
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            RefreshViewportState();
        }
    }

    public override void _EnterTree()
    {
        _exitingTree = false;
        ConnectWorldSignals();
        if (Room.HasCurrent)
            Room.Current.RegisterView(this);

        RefreshViewportState();
    }

    public override void _ExitTree()
    {
        _exitingTree = true;
        DisconnectWorldSignals();
        DetachSharedWorld();

        if (Room.HasCurrent)
            Room.Current.UnregisterView(this);

        RefreshViewportState();
    }

    public override void _Ready()
    {
        Viewport.CanvasItemDefaultTextureFilter = Godot.Viewport.DefaultCanvasItemTextureFilter.Nearest;
        Viewport.HandleInputLocally = false;
        Overlay.Texture = Viewport.GetTexture();

        if (ShouldUseWindowResolution())
            ApplyWindowResolution();

        ResetData();
        ApplySize();
        UpdateCameraPosition();
        UpdateViewportState();
    }

    /// <summary>
    ///     Creates a new <see cref="View" /> instantiated from <see cref="GameCatalog.ViewPrefab" />.
    /// </summary>
    /// <param name="index">The view index.</param>
    /// <param name="visible">Whether the view is initially visible.</param>
    /// <returns>A configured <see cref="View" /> instance.</returns>
    public static View Create(int index = 0, bool visible = true)
    {
        if (!Game.HasCurrent || Game.Current.Catalog.ViewPrefab is null)
            throw new InvalidOperationException("Game.Current.ViewPrefab is not initialised.");

        return Create(Game.Current.Catalog.ViewPrefab, index, visible);
    }

    /// <summary>
    ///     Creates a new <see cref="View" /> instantiated from the specified scene prefab.
    /// </summary>
    /// <param name="prefab">The view scene prefab.</param>
    /// <param name="index">The view index.</param>
    /// <param name="visible">Whether the view is initially visible.</param>
    /// <returns>A configured <see cref="View" /> instance.</returns>
    public static View Create(PackedScene prefab, int index = 0, bool visible = true)
    {
        ArgumentNullException.ThrowIfNull(prefab);
        View view = prefab.Instantiate<View>();
        view.Index = index;
        view.Visible = visible;
        return view;
    }

    public void ResetData()
    {
        int roomWidth = Room.HasCurrent ? PositiveOr(Room.Current.RoomWidth, Width) : Width;
        int roomHeight = Room.HasCurrent ? PositiveOr(Room.Current.RoomHeight, Height) : Height;

        Data = new ViewData
        {
            Index = Index,
            AllowUpdates = true,
            MaxVelocityX = CameraConstants.MaxVelocityX,
            MaxVelocityY = CameraConstants.MaxVelocityY,
            RightBound = roomWidth,
            BottomBound = roomHeight,
            TopBoundTarget = 0f,
            BottomBoundTarget = roomHeight,
            CameraBoundSpeed = 0,
            CoarseX = -1,
            CoarseY = -1
        };

        _cullingViewDirty = true;
    }

    /// <summary>
    ///     Edits the view's camera and viewport settings, automatically making the view visible.
    /// </summary>
    /// <param name="cameraWidth">The new horizontal resolution of the camera.</param>
    /// <param name="cameraHeight">The new vertical resolution of the camera.</param>
    /// <param name="portWidth">The new horizontal size of the viewport.</param>
    /// <param name="portHeight">The new vertical size of the viewport.</param>
    /// <param name="xPort">The new horizontal position of the viewport on the screen.</param>
    /// <param name="yPort">The new vertical position of the viewport on the screen.</param>
    public void Edit(
        int cameraWidth,
        int cameraHeight,
        int portWidth,
        int portHeight,
        int xPort,
        int yPort)
    {
        Width = cameraWidth;
        Height = cameraHeight;
        PortWidth = portWidth;
        PortHeight = portHeight;
        PortPosition = new Vector2I(xPort, yPort);
        Visible = true;

        ApplySize();
        MarkCullingDirty();
    }

    public void Update(GameState state)
    {
        if (!Visible) return;

        bool simulate = state != GameState.StopAll && Data.AllowUpdates;

        if (simulate) UpdateData();
        UpdateCameraPosition();
        if (simulate) UpdateBoundTargets();

        _cullingViewDirty = true;
    }

    public void SetCameraPosition() => UpdateCameraPosition();

    public void MarkCullingDirty() => _cullingViewDirty = true;

    public void SetCullingView(Room room)
    {
        if (!Visible || !_cullingViewDirty) return;

        ViewData data = Data;
        int cullingWidth = Width + CullingConstants.AddWidth + CullingConstants.RoundValue;
        int cullingHeight = Height + CullingConstants.AddHeight + CullingConstants.RoundValue;

        var cullingView = new CullingView(
            data.CoarseX, data.CoarseY,
            data.CoarseX + cullingWidth, data.CoarseY + cullingHeight,
            (int)FinalY, (int)data.BottomBound);

        _cullingViewDirty = false;
        room.SetCullingView(Index, cullingView);
    }

    private bool ShouldUseWindowResolution() =>
        (Index == 0 || LanSession.IsActive)
        && Game.Current is not { ScreenCount: > 1 }
        && Width == AspectRatio.ReferenceResolution.X
        && Height == AspectRatio.ReferenceResolution.Y;

    private void ApplyWindowResolution()
    {
        Vector2I resolution = LanSession.IsActive
            ? LanSession.GetSlotViewSizeVector(Index)
            : WindowManager.Resolution;
        Width = resolution.X;
        Height = resolution.Y;
        PortWidth = resolution.X;
        PortHeight = resolution.Y;
    }

    private void RefreshViewportState()
    {
        if (Room.HasCurrent)
        {
            RefreshAllViewports();
            return;
        }

        Node? parentNode = GetParent();
        if (parentNode is not null)
        {
            foreach (View sibling in parentNode.Children().OfType<View>())
                sibling.UpdateViewportState();
            return;
        }

        UpdateViewportState();
    }

    private static void RefreshAllViewports()
    {
        if (!Room.HasCurrent) return;
        Room room = Room.Current;
        for (var i = 0; i < CullingConstants.ViewCount; i++)
            room.GetView(i)?.UpdateViewportState();
    }

    private static int Coarse(float value) =>
        unchecked((int)(value - CullingConstants.RoundValue) & -CullingConstants.RoundValue);

    private static int PositiveOr(int? value, int fallback) => value is > 0 ? value.Value : fallback;
}
