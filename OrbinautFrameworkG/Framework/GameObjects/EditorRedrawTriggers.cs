namespace Framework.GameObjects;

/// <summary>
///     Editor notification triggers that request a canvas redraw on <see cref="Godot.ToolAttribute" /> game objects.
/// </summary>
[Flags]
public enum EditorRedrawTriggers : byte
{
    None = 0,
    Transform = 1 << 0,
    Visibility = 1 << 1
}
