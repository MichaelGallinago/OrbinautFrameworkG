using Godot;

namespace Framework.Utilities;

/// <summary>
///     Extension helpers for <see cref="CanvasItem" /> hierarchy operations.
/// </summary>
public static class CanvasItemExtensions
{
    /// <summary>
    ///     Calculates the effective CanvasItem Z-index by accumulating relative
    ///     ancestor indices up to a non-relative or top-level ancestor.
    /// </summary>
    /// <param name="item">The canvas item whose effective Z-index to compute.</param>
    /// <returns>The accumulated canvas Z-index.</returns>
    public static int GetEffectiveZIndex(this CanvasItem item)
    {
        int z = item.ZIndex;
        if (!item.ZAsRelative || item.TopLevel) return z;

        Node? current = item.GetParent();
        while (current is CanvasItem canvasItem)
        {
            z += canvasItem.ZIndex;
            if (!canvasItem.ZAsRelative || canvasItem.TopLevel) break;
            current = current.GetParent();
        }

        return z;
    }
}
