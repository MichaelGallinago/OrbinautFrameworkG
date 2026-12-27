using Godot;

namespace Framework.Background;

/// <summary>
///     Camera and view data shared by every parallax layer within a single frame.
/// </summary>
public readonly record struct ParallaxCameraMetrics(
    Vector2 Center,
    float Width,
    float Height,
    ParallaxCameraPose Pose,
    bool HasCamera);
