using Godot;

namespace Framework.Player.Debug;

/// <summary>
///     Describes the static preview texture and pivot settings used for a debug-spawnable object.
/// </summary>
public readonly record struct DebugPreview(Texture2D Texture, Vector2 Offset, bool Centered = true);
