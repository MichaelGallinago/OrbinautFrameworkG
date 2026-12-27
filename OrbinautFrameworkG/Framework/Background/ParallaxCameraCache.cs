using System.Runtime.CompilerServices;
using Framework.Camera;
using Framework.Rooms;
using Godot;

namespace Framework.Background;

/// <summary>
///     Computes <see cref="ParallaxCameraMetrics" /> once per frame and shares the result between all layers.
/// </summary>
public static class ParallaxCameraCache
{
    private static bool _hasCachedMetrics;
    private static int _gamePhysicsFrame = -1;
    private static int _gameRenderFrame = -1;
    private static bool _gameInPhysicsStep;
    private static ViewSnapshot _view;
    private static ParallaxCameraMetrics _metrics;

    /// <summary>
    ///     Forces the next <see cref="Get" /> call to recompute the metrics.
    /// </summary>
    public static void Invalidate()
    {
        _hasCachedMetrics = false;
        _view = default;
        _metrics = default;
    }

    /// <summary>
    ///     Gets or computes cached parallax camera metrics for the current frame.
    /// </summary>
    public static ParallaxCameraMetrics Get(Node caller)
    {
        if (!Game.HasCurrent) return default;
        Game game = Game.Current;
        View? view = Room.GetCurrentLocalView();

        ViewSnapshot snapshot = view is null
            ? default
            : new ViewSnapshot(view.FinalX, view.FinalY, view.Width, view.Height);

        return CollectMetrics(caller, view, snapshot, game);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ParallaxCameraMetrics CollectMetrics(
        Node caller, View? view, in ViewSnapshot snapshot, Game game)
    {
        int physicsFrame = game.FrameCounter;
        int renderFrame = game.RenderFrameCounter;
        bool inPhysics = game.InPhysicsStep;

        if (_hasCachedMetrics
            && _gamePhysicsFrame == physicsFrame
            && _gameRenderFrame == renderFrame
            && _gameInPhysicsStep == inPhysics
            && _metrics.HasCamera
            && snapshot == _view)
            return _metrics;

        _metrics = Compute(caller, view);
        _hasCachedMetrics = true;
        _gamePhysicsFrame = physicsFrame;
        _gameRenderFrame = renderFrame;
        _gameInPhysicsStep = inPhysics;
        _view = snapshot;
        return _metrics;
    }

    private static ParallaxCameraMetrics Compute(Node caller, View? view)
    {
        if (view is not null && view.HasAppliedCameraPosition)
        {
            var cachedPose = new ParallaxCameraPose(
                view.AppliedCameraPosition, view.AppliedCameraZoom, Vector2.Zero, 0f);
            return new ParallaxCameraMetrics(
                new Vector2(view.FinalX, view.FinalY), view.Width, view.Height, cachedPose, true);
        }

        Camera2D? activeViewCamera = view is null
            ? null
            : ValidOrNull(view.IsUsingViewport ? view.CameraNode : view.RootCamera) ?? ValidOrNull(view.CameraNode);
        Camera2D? camera = activeViewCamera ?? caller.GetViewport()?.GetCamera2D();
        if (camera is null) return default;

        var pose = new ParallaxCameraPose(camera.GlobalPosition, camera.Zoom, camera.Offset, camera.Rotation);

        if (view is not null)
            return new ParallaxCameraMetrics(
                new Vector2(view.FinalX, view.FinalY), view.Width, view.Height, pose, true);

        return GetMetricsFromBaseViewport(caller, camera, pose);
    }

    private static ParallaxCameraMetrics GetMetricsFromBaseViewport(
        Node caller, Camera2D camera, in ParallaxCameraPose pose)
    {
        Vector2 zoom = camera.Zoom;
        Vector2 visibleSize = caller.GetViewport()?.GetVisibleRect().Size ?? Vector2.Zero;
        float width = zoom.X != 0f ? visibleSize.X / zoom.X : visibleSize.X;
        float height = zoom.Y != 0f ? visibleSize.Y / zoom.Y : visibleSize.Y;

        Vector2 screenCenter = camera.GetScreenCenterPosition();
        var center = new Vector2(screenCenter.X - width * 0.5f, screenCenter.Y - height * 0.5f);

        return new ParallaxCameraMetrics(center, width, height, pose, true);
    }

    private static T? ValidOrNull<T>(T? godotObject) where T : GodotObject =>
        GodotObject.IsInstanceValid(godotObject) ? godotObject : null;

    private readonly record struct ViewSnapshot(float FinalX, float FinalY, float Width, float Height);
}
