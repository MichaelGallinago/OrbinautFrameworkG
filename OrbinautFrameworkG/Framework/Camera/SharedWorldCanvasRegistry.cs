using Godot;

namespace Framework.Camera;

/// <summary>
///     Tracks reference counts for parent viewport canvas cull mask bit 0 while views render shared worlds.
/// </summary>
public static class SharedWorldCanvasRegistry
{
    public const uint WorldVisibilityLayerBit = 0;
    public const uint WorldVisibilityLayerMask = 1u << (int)WorldVisibilityLayerBit;
    public const uint ScreenOverlayVisibilityLayerBit = 1;
    public const uint ScreenOverlayVisibilityLayerMask = 1u << (int)ScreenOverlayVisibilityLayerBit;
    public const uint SharedOverlayVisibilityMask = WorldVisibilityLayerMask | ScreenOverlayVisibilityLayerMask;

    private static readonly Dictionary<Rid, Entry> Entries = new();

    /// <summary>
    ///     Disables world visibility layer bit 0 on <paramref name="parentViewport" /> on the first acquisition.
    /// </summary>
    public static void Acquire(Viewport parentViewport)
    {
        Rid viewportRid = parentViewport.GetViewportRid();
        if (!viewportRid.IsValid) return;

        if (Entries.TryGetValue(viewportRid, out Entry entry))
        {
            Entries[viewportRid] = entry with { ReferenceCount = entry.ReferenceCount + 1 };
            return;
        }

        bool previousBit = parentViewport.GetCanvasCullMaskBit(WorldVisibilityLayerBit);
        Entries[viewportRid] = new Entry(1, previousBit);
        parentViewport.SetCanvasCullMaskBit(WorldVisibilityLayerBit, false);
    }

    /// <summary>
    ///     Releases one acquisition and restores <paramref name="parentViewport" />'s world cull bit
    ///     when refcount hits zero.
    /// </summary>
    public static void Release(Viewport? parentViewport, Rid viewportRid)
    {
        if (!viewportRid.IsValid || !Entries.TryGetValue(viewportRid, out Entry entry)) return;

        if (entry.ReferenceCount > 1)
        {
            Entries[viewportRid] = entry with { ReferenceCount = entry.ReferenceCount - 1 };
            return;
        }

        Entries.Remove(viewportRid);
        if (parentViewport is not null && GodotObject.IsInstanceValid(parentViewport))
            parentViewport.SetCanvasCullMaskBit(WorldVisibilityLayerBit, entry.PreviousWorldBit);
    }

    private readonly record struct Entry(int ReferenceCount, bool PreviousWorldBit);
}
