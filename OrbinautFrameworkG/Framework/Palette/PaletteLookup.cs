using System.Runtime.CompilerServices;
using Godot;

namespace Framework.Palette;

public sealed class PaletteLookup
{
    private const int TableSize = 512;
    private const int TableMask = TableSize - 1;
    private const int MaxRows = byte.MaxValue;
    private const int HashPrimeR = 3313;
    private const int HashPrimeG = 757;
    private const int HashPrimeB = 67;
    private const int HashShift = 6;

    private static readonly ConditionalWeakTable<Texture2D, PaletteLookup> Cache = new();
    private static PaletteLookup? _empty;

    private PaletteLookup(ImageTexture texture, int maxProbes)
    {
        Texture = texture;
        MaxProbes = maxProbes;
    }

    public static PaletteLookup Empty =>
        _empty is not null && GodotObject.IsInstanceValid(_empty.Texture)
            ? _empty
            : _empty = CreateEmpty();

    public ImageTexture Texture { get; }
    public int MaxProbes { get; }

    public static PaletteLookup GetOrCreate(Texture2D? paletteTexture)
    {
        if (paletteTexture is null) return Empty;

        if (Cache.TryGetValue(paletteTexture, out PaletteLookup? cached) && GodotObject.IsInstanceValid(cached.Texture))
            return cached;

        PaletteLookup lookup = Build(paletteTexture);
        Cache.AddOrUpdate(paletteTexture, lookup);
        return lookup;
    }

    private static PaletteLookup CreateEmpty()
    {
        var image = Image.CreateEmpty(TableSize, 1, false, Image.Format.Rgba8);
        image.Fill(new Color(0f, 0f, 0f, 0f));
        return new PaletteLookup(ImageTexture.CreateFromImage(image), 0);
    }

    private static PaletteLookup Build(Texture2D paletteTexture)
    {
        Image? image = paletteTexture.GetImage();
        if (image is null || image.GetWidth() <= 1 || image.GetHeight() <= 0) return Empty;

        var lutBytes = new byte[TableSize * 4];
        Span<uint> slotColors = stackalloc uint[TableSize];

        int rowCount = Math.Min(image.GetHeight(), MaxRows);
        var maxProbes = 0;

        for (var y = 0; y < rowCount; y++)
        {
            int probes = InsertKey(image.GetPixel(0, y), y, lutBytes, slotColors);
            if (probes > maxProbes) maxProbes = probes;
        }

        if (maxProbes == 0) return Empty;

        var lutImage = Image.CreateFromData(TableSize, 1, false, Image.Format.Rgba8, lutBytes);
        return new PaletteLookup(ImageTexture.CreateFromImage(lutImage), maxProbes);
    }

    private static int InsertKey(Color c, int row, Span<byte> lutBytes, Span<uint> slotColors)
    {
        var r = (byte)Math.Round(c.R * byte.MaxValue);
        var g = (byte)Math.Round(c.G * byte.MaxValue);
        var b = (byte)Math.Round(c.B * byte.MaxValue);

        uint packed = ((uint)r << 16) | ((uint)g << 8) | b;
        int raw = r * HashPrimeR + g * HashPrimeG + b * HashPrimeB;
        int hash = ((raw >> HashShift) ^ raw) & TableMask;

        for (var p = 0; p < TableSize; p++)
        {
            int slot = (hash + p) & TableMask;
            int offset = slot * 4;
            if (lutBytes[offset + 3] == 0)
            {
                slotColors[slot] = packed;
                lutBytes[offset] = r;
                lutBytes[offset + 1] = g;
                lutBytes[offset + 2] = b;
                lutBytes[offset + 3] = (byte)(row + 1);
                return p + 1;
            }

            if (slotColors[slot] == packed) return p + 1;
        }

        return 0;
    }
}
