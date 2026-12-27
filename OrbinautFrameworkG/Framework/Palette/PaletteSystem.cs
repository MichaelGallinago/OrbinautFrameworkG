using Godot;

namespace Framework.Palette;

public sealed class PaletteSystem
{
    public const int TotalSlotCount = 256;
    public const int MapObject = 0;
    public const int MapPlayer = 1;
    public const int MapLevel = 2;
    public const float DefaultBound = 65535f;

    private readonly Dictionary<int, PaletteEntry> _entries = new();

    public float PaletteBound { get; set; } = DefaultBound;
    public int? CurrentEntry { get; private set; }
    public int? PreviousEntry { get; private set; }
    public int IndexVersion { get; private set; }

    /// <summary>
    ///     Loads the primary (A) and secondary (B) palette data from two textures.
    /// </summary>
    /// <param name="entry">The palette entry identifier.</param>
    /// <param name="paletteA">The primary palette texture.</param>
    /// <param name="paletteB">The secondary palette texture (optional).</param>
    public void Load(int entry, Texture2D? paletteA = null, Texture2D? paletteB = null)
    {
        if (_entries.TryGetValue(entry, out PaletteEntry? paletteEntry))
            paletteEntry.Reset(paletteA, paletteB);
        else
            _entries[entry] = new PaletteEntry(paletteA, paletteB);

        IndexVersion++;
    }

    public bool HasEntry(int entry) => _entries.ContainsKey(entry);

    /// <summary>
    ///     Clears all registered palette entries and resets state.
    /// </summary>
    public void Clear()
    {
        _entries.Clear();
        CurrentEntry = null;
        PreviousEntry = null;
        IndexVersion = 0;
        PaletteBound = DefaultBound;
    }

    /// <summary>
    ///     Sets the colour index for the given slots.
    /// </summary>
    /// <param name="entry">The palette entry identifier.</param>
    /// <param name="slots">A span of slots to update.</param>
    /// <param name="index">The colour index to set.</param>
    public void SetIndex(int entry, ReadOnlySpan<int> slots, int index)
    {
        if (_entries.TryGetValue(entry, out PaletteEntry? paletteEntry) && paletteEntry.SetIndex(slots, index))
            IndexVersion++;
    }

    /// <summary>
    ///     Retrieves the colour index for a given slot.
    /// </summary>
    /// <param name="entry">The palette entry identifier.</param>
    /// <param name="slot">A slot to retrieve the index from.</param>
    /// <returns>The colour index for the slot.</returns>
    public int GetIndex(int entry, int slot) =>
        _entries.TryGetValue(entry, out PaletteEntry? paletteEntry) ? paletteEntry.GetIndex(slot) : 0;

    /// <summary>
    ///     Registers the palette rotation for the given slots.
    /// </summary>
    /// <param name="entry">The palette entry identifier.</param>
    /// <param name="slots">A span of slots to update.</param>
    /// <param name="duration">The duration per one colour index, in game steps.</param>
    /// <param name="loopIndex">The colour index to loop back to.</param>
    /// <param name="endIndex">The ending colour index.</param>
    /// <param name="index">The colour index to set (optional).</param>
    public void SetRotation(
        int entry, ReadOnlySpan<int> slots, int duration, int loopIndex, int endIndex, int? index = null)
    {
        if (_entries.TryGetValue(entry, out PaletteEntry? paletteEntry) &&
            paletteEntry.SetRotation(slots, duration, loopIndex, endIndex, index))
            IndexVersion++;
    }

    /// <summary>
    ///     Stops the palette rotation for the given slots.
    /// </summary>
    /// <param name="entry">The palette entry identifier.</param>
    /// <param name="slots">A span of slots to stop the rotation for.</param>
    /// <param name="index">The colour index to set (optional).</param>
    public void StopRotation(int entry, ReadOnlySpan<int> slots, int? index = null)
    {
        if (_entries.TryGetValue(entry, out PaletteEntry? paletteEntry) && paletteEntry.StopRotation(slots, index))
            IndexVersion++;
    }

    /// <summary>
    ///     Activates palette rendering for the specified palette entry.
    /// </summary>
    /// <param name="entry">The palette entry identifier.</param>
    public void Draw(int entry)
    {
        PreviousEntry = CurrentEntry;
        CurrentEntry = entry;
    }

    /// <summary>
    ///     Restores the previously active palette entry. If no previous palette entry exists,
    ///     palette rendering is disabled.
    /// </summary>
    public void DrawPrevious()
    {
        int? previous = PreviousEntry;
        if (previous is null)
            StopDraw();
        else
            Draw(previous.Value);
    }

    /// <summary>
    ///     Disables palette rendering and resets the active palette shader.
    /// </summary>
    public void StopDraw()
    {
        PreviousEntry = null;
        CurrentEntry = null;
    }

    public void Update()
    {
        var changed = false;

        foreach (PaletteEntry paletteEntry in _entries.Values)
            changed |= paletteEntry.Update();

        if (changed)
            IndexVersion++;
    }

    /// <summary>
    ///     Retrieves the colour index array for the specified palette entry.
    /// </summary>
    /// <param name="entry">The palette entry identifier.</param>
    /// <returns>The colour index array, or null if the entry does not exist.</returns>
    public int[]? GetIndices(int entry) =>
        _entries.TryGetValue(entry, out PaletteEntry? paletteEntry) ? paletteEntry.Indices : null;

    /// <summary>
    ///     Retrieves the revision counter for the specified palette entry.
    /// </summary>
    public int GetEntryVersion(int entry) =>
        _entries.TryGetValue(entry, out PaletteEntry? paletteEntry) ? paletteEntry.Version : -1;

    public Texture2D? GetTextureA(int entry) =>
        _entries.TryGetValue(entry, out PaletteEntry? paletteEntry) ? paletteEntry.TextureA : null;

    public Texture2D? GetTextureB(int entry) =>
        _entries.TryGetValue(entry, out PaletteEntry? paletteEntry) ? paletteEntry.TextureB : null;

    public PaletteLookup GetLookupA(int entry) =>
        _entries.TryGetValue(entry, out PaletteEntry? paletteEntry) ? paletteEntry.LookupA : PaletteLookup.Empty;

    public PaletteLookup GetLookupB(int entry) =>
        _entries.TryGetValue(entry, out PaletteEntry? paletteEntry) ? paletteEntry.LookupB : PaletteLookup.Empty;

    public float GetNormalizedBoundY(double height, double cameraY, double cameraHeight)
    {
        if (height <= 0.0) return 1f;

        double scale = cameraHeight > 0.0 ? height / cameraHeight : 1.0;
        double boundY = (PaletteBound - cameraY) * scale;
        if (boundY >= height) return 1f;
        if (boundY <= 0.0) return 0f;

        var top = (int)boundY;
        return (float)(top / height);
    }

    public PaletteEntry? GetEntry(int entry) => _entries.GetValueOrDefault(entry);
}
