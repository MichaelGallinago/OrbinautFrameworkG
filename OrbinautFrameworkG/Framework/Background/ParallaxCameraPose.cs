using Godot;

namespace Framework.Background;

/// <summary>
///     Camera transform values that require a parallax layer to be redrawn when they change.
/// </summary>
public readonly record struct ParallaxCameraPose(Vector2 Position, Vector2 Zoom, Vector2 Offset, float Rotation);
