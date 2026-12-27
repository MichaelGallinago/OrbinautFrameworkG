namespace Framework.GameObjects;

/// <summary>
///     Generates editor-only transform notification setup and redraw dispatch for a <see cref="GameObjectAttribute" />
///     class marked with <see cref="Godot.ToolAttribute" />.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class EditorRedrawAttribute(EditorRedrawTriggers triggers = EditorRedrawTriggers.Transform) : Attribute
{
    public EditorRedrawTriggers Triggers { get; } = triggers;
}
