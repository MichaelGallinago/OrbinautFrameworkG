using Framework.Rooms.StageDirectors;
using Framework.Shaders;
using Framework.Utilities;
using Godot;

namespace Framework.Background;

public readonly record struct LineScrollDrawParams(
    Rid CanvasItemRid,
    Game Game,
    Vector4 AtlasParams,
    Rid TextureRid,
    int Width,
    int Height,
    float OriginX,
    float FactorX,
    float LineFactorX,
    float LineHeight,
    float DrawOffsetX,
    float CameraX,
    float DrawPositionX,
    float ScaleY,
    float HorizontalMin,
    float HorizontalMax);

public struct ParallaxLineScrollRenderer
{
    private ShaderMaterial? _material;
    private UniformCache _uniformCache;

    public void ClearOnExit(Parallax owner)
    {
        if (ReferenceEquals(owner.Material, _material))
            owner.Material = null;
        _material = null;
        _uniformCache = default;
    }

    public void SyncMaterial(Parallax owner)
    {
        if (EngineState.IsEditor) return;

        if (StageDirectorPalette.TryRefreshParallaxMaterial(owner))
        {
            _uniformCache = default;
            return;
        }

        if (owner.UsesLineScrollShader) return;

        if (_material is not null && ReferenceEquals(owner.Material, _material))
            owner.Material = null;
        _uniformCache = default;
    }

    public bool TryDraw(Parallax owner, in LineScrollDrawParams p)
    {
        ShaderMaterial? material = ResolveMaterial(owner);
        if (material is null) return false;

        float scaledHeight = p.Height * p.ScaleY;
        if (scaledHeight == 0f) return true;

        float quadX = MathF.Floor(p.HorizontalMin);
        float quadWidth = MathF.Ceiling(p.HorizontalMax) - quadX;
        if (quadWidth <= 0f) return true;

        float linesTotal = p.Height / p.LineHeight;
        var linesCount = (int)MathF.Ceiling(linesTotal);
        if (linesCount <= 0) return true;

        float factorStep = (p.LineFactorX - p.FactorX) / linesTotal;
        float invLinesMinusOne = linesCount > 1 ? 1f / (linesCount - 1) : 0f;
        float camDistX = p.CameraX + p.Game.Stage.BackgroundDistanceX;
        float baseAnchorX = p.OriginX - p.Game.Stage.BackgroundDistanceX - p.DrawPositionX;

        var spriteParams = new Vector4(p.Width, p.Height, 1f / p.Width, 1f / p.LineHeight);
        Vector4 quadParams = p.ScaleY >= 0f
            ? new Vector4(quadX, quadWidth, 0f, p.Height)
            : new Vector4(quadX, quadWidth, p.Height, -p.Height);
        var scrollParams = new Vector4(
            camDistX * (1f - p.FactorX),
            -camDistX * factorStep,
            baseAnchorX,
            p.DrawOffsetX * invLinesMinusOne);

        UpdateUniforms(material, p.AtlasParams, spriteParams, quadParams, scrollParams);

        float quadY = scaledHeight > 0f ? 0f : scaledHeight;
        var destination = new Rect2(quadX, quadY, quadWidth, MathF.Abs(scaledHeight));
        RenderingServer.CanvasItemAddTextureRect(p.CanvasItemRid, destination, p.TextureRid);
        return true;
    }

    private ShaderMaterial? ResolveMaterial(Parallax owner)
    {
        if (owner.Material is ShaderMaterial existing &&
            (ReferenceEquals(existing, _material) ||
             StageDirectorPalette.IsLineScrollPaletteMaterial(owner, existing)))
            return existing;

        Shader? shader = Game.HasCurrent ? Game.Current.Catalog.ParallaxLineScrollShader : null;
        if (shader is null) return null;

        _material = new ShaderMaterial { Shader = shader };
        owner.Material = _material;
        owner.UseParentMaterial = false;
        _uniformCache = default;
        return _material;
    }

    private void UpdateUniforms(
        ShaderMaterial material,
        Vector4 atlasParams,
        Vector4 spriteParams,
        Vector4 quadParams,
        Vector4 scrollParams)
    {
        ref UniformCache cache = ref _uniformCache;
        bool reset = !ReferenceEquals(cache.Material, material);
        if (reset)
            cache.Material = material;

        SetIfChanged(
            material, ParallaxLineScrollShaderParams.AtlasParams,
            ref cache.AtlasParams, atlasParams, reset);
        SetIfChanged(
            material, ParallaxLineScrollShaderParams.SpriteParams,
            ref cache.SpriteParams, spriteParams, reset);
        SetIfChanged(
            material, ParallaxLineScrollShaderParams.QuadParams,
            ref cache.QuadParams, quadParams, reset);
        SetIfChanged(
            material, ParallaxLineScrollShaderParams.ScrollParams,
            ref cache.ScrollParams, scrollParams, reset);
    }

    private static void SetIfChanged(
        ShaderMaterial material,
        StringName param,
        ref Vector4 cached,
        Vector4 value,
        bool force)
    {
        if (!force && cached == value) return;
        cached = value;
        material.SetShaderParameter(param, value);
    }

    private struct UniformCache
    {
        public ShaderMaterial? Material;
        public Vector4 AtlasParams;
        public Vector4 SpriteParams;
        public Vector4 QuadParams;
        public Vector4 ScrollParams;
    }
}
