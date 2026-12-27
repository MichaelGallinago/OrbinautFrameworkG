using Framework.Shaders;
using Framework.Utilities;
using Godot;

namespace Framework.Palette;

public sealed partial class PaletteLayer : CanvasLayer
{
    private const int OverlayLayer = 99;
    private const double DefaultCameraHeight = 224;

    public static readonly ImageTexture IdentityTexture = CreateSinglePixelTexture(new Color(1f, 1f, 1f));
    public static readonly int[] IdentityIndices = CreateIndexArray(1);
    public static readonly int[] IdentityIndicesZero = CreateIndexArray(0);

    private float _lastBoundY = float.NaN;
    private int _lastEntry = -1;
    private int _lastIndexVersion = -1;
    private Vector2I _lastSize;

    [Export] private Shader _paletteShader = null!;

    [Export] public SubViewport Viewport { get; private set; } = null!;
    [Export] public Sprite2D Overlay { get; private set; } = null!;
    [Export] public double CameraY { get; set; }
    [Export] public double CameraHeight { get; set; } = DefaultCameraHeight;

    public override void _Ready()
    {
        Layer = OverlayLayer;

        Viewport.TransparentBg = true;
        Viewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;

        Overlay.Centered = false;
        Overlay.Texture = Viewport.GetTexture();
        Overlay.Material ??= new ShaderMaterial { Shader = _paletteShader };
    }

    public override void _Process(double delta)
    {
        PaletteSystem palette = Game.Current.Palette;
        SubViewport viewport = Viewport;
        Sprite2D overlay = Overlay;
        if (overlay.Material is not ShaderMaterial material) return;

        Vector2I size = viewport.Size;
        SubViewport.UpdateMode desiredMode = size is { X: > 0, Y: > 0 }
            ? SubViewport.UpdateMode.Always
            : SubViewport.UpdateMode.Disabled;
        if (viewport.RenderTargetUpdateMode != desiredMode)
            viewport.RenderTargetUpdateMode = desiredMode;

        float boundY = palette.GetNormalizedBoundY(size.Y, CameraY, CameraHeight);

        int? entry = palette.CurrentEntry;
        int entryValue = entry ?? -1;
        int indexVersion = palette.IndexVersion;
        if (entryValue == _lastEntry
            && indexVersion == _lastIndexVersion
            && boundY.IsExactlyEqual(_lastBoundY)
            && size == _lastSize)
            return;

        _lastEntry = entryValue;
        _lastIndexVersion = indexVersion;
        _lastBoundY = boundY;
        _lastSize = size;

        if (entry is null || size.X <= 0 || size.Y <= 0)
        {
            SetIdentityConfiguration(material);
            return;
        }

        int[] indices = palette.GetIndices(entry.Value) ?? IdentityIndices;
        PaletteLookup lookupA = palette.GetLookupA(entry.Value);
        PaletteLookup lookupB = palette.GetLookupB(entry.Value);
        using var indicesVariant = Variant.CreateFrom(indices.AsSpan());
        material.SetShaderParameter(PaletteMultimapShaderParams.Indices, indicesVariant);
        material.SetShaderParameter(PaletteMultimapShaderParams.BoundY, boundY);
        Texture2D textureA = palette.GetTextureA(entry.Value) ?? IdentityTexture;
        material.SetShaderParameter(PaletteMultimapShaderParams.TextureA, textureA);
        Texture2D textureB = palette.GetTextureB(entry.Value) ?? IdentityTexture;
        material.SetShaderParameter(PaletteMultimapShaderParams.TextureB, textureB);
        material.SetShaderParameter(PaletteMultimapShaderParams.LutA, lookupA.Texture);
        material.SetShaderParameter(PaletteMultimapShaderParams.MaxProbesA, lookupA.MaxProbes);
        material.SetShaderParameter(PaletteMultimapShaderParams.LutB, lookupB.Texture);
        material.SetShaderParameter(PaletteMultimapShaderParams.MaxProbesB, lookupB.MaxProbes);
    }

    private static void SetIdentityConfiguration(ShaderMaterial material)
    {
        ImageTexture emptyLut = PaletteLookup.Empty.Texture;
        using var identityIndicesVariant = Variant.CreateFrom(IdentityIndicesZero.AsSpan());
        material.SetShaderParameter(PaletteMultimapShaderParams.Indices, identityIndicesVariant);
        material.SetShaderParameter(PaletteMultimapShaderParams.BoundY, 1f);
        material.SetShaderParameter(PaletteMultimapShaderParams.TextureA, IdentityTexture);
        material.SetShaderParameter(PaletteMultimapShaderParams.TextureB, IdentityTexture);
        material.SetShaderParameter(PaletteMultimapShaderParams.LutA, emptyLut);
        material.SetShaderParameter(PaletteMultimapShaderParams.MaxProbesA, 0);
        material.SetShaderParameter(PaletteMultimapShaderParams.LutB, emptyLut);
        material.SetShaderParameter(PaletteMultimapShaderParams.MaxProbesB, 0);
    }

    private static ImageTexture CreateSinglePixelTexture(Color color)
    {
        var image = Image.CreateEmpty(1, 1, false, Image.Format.Rgba8);
        image.Fill(color);
        return ImageTexture.CreateFromImage(image);
    }

    private static int[] CreateIndexArray(int value)
    {
        var indices = new int[PaletteSystem.TotalSlotCount];
        Array.Fill(indices, value);
        return indices;
    }
}
