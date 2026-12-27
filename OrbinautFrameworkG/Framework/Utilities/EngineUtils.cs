using System.Runtime.CompilerServices;
using Godot;

namespace Framework.Utilities;

public static class EngineUtils
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void QueueRedrawInEditor(this CanvasItem canvasItem)
    {
#if TOOLS
        if (EngineState.IsEditor)
            canvasItem.QueueRedraw();
#endif
    }
}
