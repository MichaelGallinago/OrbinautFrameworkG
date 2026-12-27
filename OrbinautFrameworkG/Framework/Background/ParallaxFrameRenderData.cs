using Godot;

namespace Framework.Background;

public readonly record struct ParallaxFrameRenderData(
    Texture2D Texture,
    Rid TextureRid,
    Vector2 RegionOffset,
    Vector4 AtlasParams,
    bool IsAtlas,
    bool CanDrawDirect)
{
    private static readonly Vector4 DefaultAtlasParams = new(0.5f, 0.5f, 1f, 1f);

    public static ParallaxFrameRenderData Create(Texture2D? texture)
    {
        switch (texture)
        {
            case null: return default;
            case AtlasTexture atlas:
            {
                Texture2D? baseAtlas = atlas.Atlas;
                if (baseAtlas is null || atlas.Margin != default || atlas.FilterClip)
                    return new ParallaxFrameRenderData(
                        texture, default, Vector2.Zero, DefaultAtlasParams, true, false);

                Rid atlasRid = baseAtlas.GetRid();
                Rect2 region = atlas.Region;
                Vector4 atlasParams = ComputeAtlasParams(baseAtlas.GetSize(), region.Position);
                return new ParallaxFrameRenderData(
                    texture, atlasRid, region.Position, atlasParams, true, atlasRid.IsValid);
            }
        }

        Rid textureRid = texture.GetRid();
        Vector4 standaloneParams = ComputeAtlasParams(texture.GetSize(), Vector2.Zero);
        return new ParallaxFrameRenderData(texture, textureRid, Vector2.Zero, standaloneParams, false,
            textureRid.IsValid);
    }

    private static Vector4 ComputeAtlasParams(Vector2 textureSize, Vector2 regionOrigin)
    {
        if (textureSize is not { X: > 0f, Y: > 0f }) return DefaultAtlasParams;

        float texelX = 1f / textureSize.X;
        float texelY = 1f / textureSize.Y;
        return new Vector4(
            (regionOrigin.X + 0.5f) * texelX,
            (regionOrigin.Y + 0.5f) * texelY,
            texelX,
            texelY);
    }
}
