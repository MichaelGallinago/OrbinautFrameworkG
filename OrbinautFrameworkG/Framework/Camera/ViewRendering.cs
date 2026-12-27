using Framework.Culling;
using Framework.Network;
using Framework.Rooms;
using Framework.Utilities;
using Framework.Window;
using Godot;
using ZLinq;

namespace Framework.Camera;

public sealed partial class View
{
    private Viewport? _attachedParentViewport;
    private Rid _attachedParentViewportRid;
    private bool _attachedToSharedWorld;
    private bool _cameraPositionDirty;
    private uint _ownCanvasCullMask = uint.MaxValue;
    private World2D? _ownWorld2D;
    private Vector2 _pendingCameraPosition;
    private bool _worldSignalsConnected;

    private static int PrimaryViewIndex => LanSession.IsActive ? LanSession.LocalPlayerIndex : 0;

    /// <summary>
    ///     Updates the viewport update mode, overlay visibility,
    ///     and root camera state based on whether viewport rendering is currently required.
    /// </summary>
    public void UpdateViewportState() => UpdateViewportState(null);

    public void SyncRenderCameraPosition()
    {
        if (!_cameraPositionDirty) return;

        _cameraPositionDirty = false;
        ApplyCameraPosition(_pendingCameraPosition);
    }

    private void UpdateCameraPosition()
    {
        ViewData data = Data;

        float rawX = MathF.Floor(data.RawX + data.OffsetX);
        float rawY = MathF.Floor(data.RawY + data.OffsetY);

        float x = MathF.Floor(MathG.ClampMaxWins(rawX, data.LeftBound, data.RightBound - Width)) + data.ShakeOffset;
        float y = MathF.Floor(MathG.ClampMaxWins(rawY, data.TopBound, data.BottomBound - Height)) + data.ShakeOffset;

        data.CoarseX = Coarse(x);
        data.CoarseY = Coarse(y);

        FinalX = x;
        FinalY = y;

        var cameraPosition = new Vector2(
            x - HorizontalBuffer + (PortWidth + DoubleHorizontalBuffer) * 0.5f,
            y + PortHeight * 0.5f);

        _pendingCameraPosition = cameraPosition;
        if (Game.DeferNativeTransforms)
        {
            _cameraPositionDirty = cameraPosition != AppliedCameraPosition;
            return;
        }

        _cameraPositionDirty = false;
        ApplyCameraPosition(cameraPosition);
    }

    private void ApplyCameraPosition(Vector2 cameraPosition)
    {
        if (cameraPosition == AppliedCameraPosition) return;

        AppliedCameraPosition = cameraPosition;
        CameraNode.Position = cameraPosition;
        RootCamera.Position = cameraPosition;
    }

    private void ApplySize()
    {
        Viewport.Size = new Vector2I(PortWidth + DoubleHorizontalBuffer, PortHeight);

        Overlay.RegionEnabled = true;
        Overlay.RegionRect = new Rect2(HorizontalBuffer, 0, PortWidth, PortHeight);
        Overlay.Position = PortPosition;

        var zoom = new Vector2(
            (PortWidth + DoubleHorizontalBuffer) / (float)(Width + DoubleHorizontalBuffer),
            PortHeight / (float)Height);

        AppliedCameraZoom = zoom;
        CameraNode.Zoom = zoom;
        RootCamera.Zoom = zoom;

        UpdateViewportState();
    }

    private void UpdateViewportState(Node? excludingWorldChild)
    {
        if (_exitingTree)
        {
            IsUsingViewport = false;
            DetachSharedWorld();
            return;
        }

        bool hasWorldObjects = HasWorldObjects(excludingWorldChild);
        bool useViewport = Visible && RenderEnabled && ShouldRenderThroughViewport(hasWorldObjects);
        bool wantsSharedWorld = useViewport && !hasWorldObjects && IsInsideTree() && HasIsolatedOverlay();

        if (wantsSharedWorld && !CanShareParentViewport())
        {
            useViewport = false;
            wantsSharedWorld = false;
        }

        UpdateSharedWorldBinding(wantsSharedWorld);

        SubViewport.UpdateMode desiredMode = useViewport
            ? SubViewport.UpdateMode.Always
            : SubViewport.UpdateMode.Disabled;

        IsUsingViewport = useViewport;
        if (Viewport.RenderTargetUpdateMode != desiredMode)
            Viewport.RenderTargetUpdateMode = desiredMode;

        if (useViewport && Overlay.Texture is null)
            Overlay.Texture = Viewport.GetTexture();

        if (Overlay.Visible != useViewport)
            Overlay.Visible = useViewport;

        SyncViewportCamera(useViewport);
        UpdateRootCamera(useViewport);
    }

    private bool ShouldRenderThroughViewport(bool hasWorldObjects) =>
        OverscanEnabled ||
        hasWorldObjects ||
        IsMultiViewActive() ||
        Index != PrimaryViewIndex;

    private bool HasIsolatedOverlay() =>
        OverlayLayer is not null || Overlay.GetParent() is CanvasLayer;

    private bool CanShareParentViewport()
    {
        Viewport? parentViewport = GetViewport();
        if (parentViewport is null || parentViewport == Viewport || parentViewport.World2D is null) return false;

        if (parentViewport is Godot.Window) return true;

        return parentViewport is SubViewport subViewport
               && (subViewport.Size == new Vector2I(PortWidth, PortHeight) ||
                   subViewport.Size == WindowManager.Resolution);
    }

    private void SyncViewportCamera(bool useViewport)
    {
        if (!useViewport || !CameraNode.IsInsideTree()) return;

        if (!CameraNode.IsCurrent())
            CameraNode.MakeCurrent();
        CameraNode.ForceUpdateScroll();
    }

    private void UpdateSharedWorldBinding(bool useSharedWorld)
    {
        if (useSharedWorld)
            AttachSharedWorld();
        else
            DetachSharedWorld();
    }

    private void AttachSharedWorld()
    {
        Viewport? parentViewport = GetViewport();
        World2D? sharedWorld = parentViewport?.World2D;
        if (parentViewport is null || sharedWorld is null) return;

        Rid parentViewportRid = parentViewport.GetViewportRid();
        if (_attachedToSharedWorld
            && _attachedParentViewportRid == parentViewportRid
            && Viewport.World2D == sharedWorld)
            return;

        if (_attachedToSharedWorld)
            DetachSharedWorld();

        _ownWorld2D ??= Viewport.World2D;
        _ownCanvasCullMask = Viewport.CanvasCullMask;
        Viewport.World2D = sharedWorld;
        Viewport.TransparentBg = false;
        Viewport.CanvasCullMask = SharedWorldCanvasRegistry.WorldVisibilityLayerMask;
        Overlay.VisibilityLayer |= SharedWorldCanvasRegistry.ScreenOverlayVisibilityLayerMask;

        SharedWorldCanvasRegistry.Acquire(parentViewport);
        _attachedParentViewport = parentViewport;
        _attachedParentViewportRid = parentViewportRid;
        _attachedToSharedWorld = true;
    }

    private void DetachSharedWorld()
    {
        if (!_attachedToSharedWorld) return;
        _attachedToSharedWorld = false;

        if (IsInstanceValid(Viewport))
        {
            Viewport.World2D = _ownWorld2D;
            Viewport.TransparentBg = true;
            Viewport.CanvasCullMask = _ownCanvasCullMask;
        }

        SharedWorldCanvasRegistry.Release(_attachedParentViewport, _attachedParentViewportRid);
        _attachedParentViewport = null;
        _attachedParentViewportRid = default;
    }

    private void UpdateRootCamera(bool viewportInUse)
    {
        bool active = Index == PrimaryViewIndex && Visible && RenderEnabled && !viewportInUse;
        if (RootCamera.Enabled == active && (!active || RootCamera.IsCurrent())) return;

        RootCamera.Enabled = active;
        if (active && RootCamera.IsInsideTree())
            RootCamera.MakeCurrent();
    }

    private bool HasWorldObjects(Node? excluding = null)
    {
        foreach (Node child in World.Children())
            if (child != CameraNode && child != excluding)
                return true;

        return false;
    }

    private bool IsMultiViewActive()
    {
        if (Room.HasCurrent) return HasMultipleRenderedViews();

        Node? parent = GetParent();
        return parent is not null && HasMultipleRenderedSiblings(parent);
    }

    private static bool HasMultipleRenderedViews()
    {
        if (!Room.HasCurrent) return false;
        var count = 0;
        for (var i = 0; i < CullingConstants.ViewCount; i++)
        {
            if (Room.Current.GetView(i) is not { Visible: true, RenderEnabled: true }) continue;
            if (++count > 1) return true;
        }

        return false;
    }

    private static bool HasMultipleRenderedSiblings(Node parent)
    {
        var count = 0;
        foreach (View view in parent.Children().OfType<View>())
        {
            if (view is not { Visible: true, RenderEnabled: true }) continue;
            if (!view.IsInsideTree()) continue;
            if (++count > 1) return true;
        }

        return false;
    }

    private void ConnectWorldSignals()
    {
        if (_worldSignalsConnected) return;

        World.ChildEnteredTree += OnWorldChildEntered;
        World.ChildExitingTree += OnWorldChildExiting;
        _worldSignalsConnected = true;
    }

    private void DisconnectWorldSignals()
    {
        if (!_worldSignalsConnected) return;

        World.ChildEnteredTree -= OnWorldChildEntered;
        World.ChildExitingTree -= OnWorldChildExiting;
        _worldSignalsConnected = false;
    }

    private void OnWorldChildEntered(Node node)
    {
        if (node != CameraNode)
            UpdateViewportState();
    }

    private void OnWorldChildExiting(Node node)
    {
        if (node != CameraNode)
            UpdateViewportState(node);
    }
}
