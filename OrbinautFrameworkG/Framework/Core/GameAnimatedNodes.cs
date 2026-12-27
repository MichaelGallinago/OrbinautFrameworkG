using Godot;

namespace Framework.Core;

/// <summary>
///     Manages background and foreground animated layers to pause or resume them with game state.
/// </summary>
public static class GameAnimatedNodes
{
    /// <summary>
    ///     Applies the paused or running process mode to the specified canvas item layers.
    /// </summary>
    public static void ApplyState(CanvasItem[] nodes, bool paused, ref bool isPaused)
    {
        isPaused = paused;
        Node.ProcessModeEnum mode = paused ? Node.ProcessModeEnum.Disabled : Node.ProcessModeEnum.Inherit;
        foreach (CanvasItem node in nodes)
            if (GodotObject.IsInstanceValid(node))
                node.ProcessMode = mode;
    }
}
