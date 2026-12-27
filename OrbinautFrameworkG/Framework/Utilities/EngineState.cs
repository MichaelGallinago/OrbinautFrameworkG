using Godot;

namespace Framework.Utilities;

/// <summary>
///     Caches static Godot engine runtime mode flags to avoid repeated native interop calls.
/// </summary>
public static class EngineState
{
    public static readonly bool IsEditor = Engine.IsEditorHint();
}
