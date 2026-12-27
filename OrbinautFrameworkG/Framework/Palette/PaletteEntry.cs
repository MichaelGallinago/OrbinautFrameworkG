using Godot;

namespace Framework.Palette;

public sealed class PaletteEntry
{
    private readonly int[] _durations = new int[PaletteSystem.TotalSlotCount];
    private readonly int[] _endIndices = new int[PaletteSystem.TotalSlotCount];
    private readonly int[] _loopIndices = new int[PaletteSystem.TotalSlotCount];
    private readonly int[] _timers = new int[PaletteSystem.TotalSlotCount];

    private int _maxRotatingSlot = -1;

    public PaletteEntry(Texture2D? textureA, Texture2D? textureB)
    {
        TextureA = textureA;
        TextureB = textureB;
        LookupA = PaletteLookup.GetOrCreate(textureA);
        LookupB = PaletteLookup.GetOrCreate(textureB);
        Array.Fill(Indices, 1);
    }

    public Texture2D? TextureA { get; private set; }
    public Texture2D? TextureB { get; private set; }
    public PaletteLookup LookupA { get; private set; }
    public PaletteLookup LookupB { get; private set; }
    public int[] Indices { get; } = new int[PaletteSystem.TotalSlotCount];

    public int Version { get; private set; }
    public int TextureVersion { get; private set; }

    public void Reset(Texture2D? textureA, Texture2D? textureB)
    {
        Array.Clear(_durations);
        Array.Clear(_timers);
        Array.Clear(_loopIndices);
        Array.Clear(_endIndices);
        Array.Fill(Indices, 1);
        _maxRotatingSlot = -1;
        TextureA = textureA;
        TextureB = textureB;
        LookupA = PaletteLookup.GetOrCreate(textureA);
        LookupB = PaletteLookup.GetOrCreate(textureB);
        Version++;
        TextureVersion++;
    }

    public int GetIndex(int slot) => slot switch
    {
        >= PaletteSystem.TotalSlotCount => Indices[PaletteSystem.TotalSlotCount - 1],
        < 0 => 0,
        _ => Indices[slot]
    };

    public bool SetIndex(ReadOnlySpan<int> slots, int index)
    {
        var changed = false;

        foreach (int slot in slots)
        {
            if (slot is < 0 or >= PaletteSystem.TotalSlotCount) continue;

            _timers[slot] = _durations[slot];

            if (Indices[slot] == index) continue;

            Indices[slot] = index;
            changed = true;
        }

        if (changed)
            Version++;

        return changed;
    }

    public bool SetRotation(ReadOnlySpan<int> slots, int duration, int loopIndex, int endIndex, int? index)
    {
        var changed = false;

        foreach (int slot in slots)
        {
            if (slot is < 0 or >= PaletteSystem.TotalSlotCount) continue;

            if (_durations[slot] != duration)
                _timers[slot] = duration;

            _loopIndices[slot] = loopIndex;
            _endIndices[slot] = endIndex;
            _durations[slot] = duration;

            if (duration > 0 && slot > _maxRotatingSlot)
                _maxRotatingSlot = slot;

            if (index is null || Indices[slot] == index.Value) continue;

            Indices[slot] = index.Value;
            changed = true;
        }

        if (changed)
            Version++;

        return changed;
    }

    public bool StopRotation(ReadOnlySpan<int> slots, int? index)
    {
        var changed = false;

        foreach (int slot in slots)
        {
            if (slot is < 0 or >= PaletteSystem.TotalSlotCount) continue;

            _durations[slot] = 0;
            _timers[slot] = 0;

            if (index is null || Indices[slot] == index.Value) continue;

            Indices[slot] = index.Value;
            changed = true;
        }

        if (changed)
            Version++;

        return changed;
    }

    public bool Update()
    {
        if (_maxRotatingSlot < 0) return false;

        var changed = false;
        int maxRotatingSlot = -1;
        int limit = _maxRotatingSlot;

        for (var i = 0; i <= limit; i++)
        {
            int duration = _durations[i];
            if (duration <= 0) continue;

            if (--_timers[i] <= 0)
            {
                if (++Indices[i] > _endIndices[i])
                {
                    Indices[i] = _loopIndices[i];

                    if (_loopIndices[i] == _endIndices[i])
                        _durations[i] = 0;
                }

                _timers[i] = duration;
                changed = true;
            }

            if (_durations[i] > 0)
                maxRotatingSlot = i;
        }

        _maxRotatingSlot = maxRotatingSlot;

        if (changed)
            Version++;

        return changed;
    }
}
