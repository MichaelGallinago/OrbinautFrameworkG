using System.Runtime.CompilerServices;
using Framework.Rooms;
using Framework.Utilities;
using Godot;

namespace Framework.Background;

public sealed partial class Parallax
{
    private Rect2 FullSource => new(0f, 0f, Width, Height);

    public override void _Draw()
    {
#if TOOLS
        if (EngineState.IsEditor)
        {
            DrawEditorPreview();
            return;
        }
#endif
        DrawRuntimeParallax();
    }

    /// <summary>
    ///     Samples the horizontal scanline deformation shift for a parallax row.
    /// </summary>
    public static float SampleDeformationShift(
        int[] deformation,
        int timeOffset,
        float cameraY,
        float deformationFactor,
        float drawY,
        float lineAnchorY)
    {
        if (deformation.Length == 0) return 0f;

        var cameraOffset = (int)MathF.Floor(cameraY * deformationFactor);
        var screenY = (int)MathF.Floor(drawY + lineAnchorY - cameraY);
        int index = (cameraOffset + timeOffset + screenY) % deformation.Length;
        if (index < 0) index += deformation.Length;
        return deformation[index];
    }

    private void DrawRuntimeParallax()
    {
        if (!Game.HasCurrent || _frameTexture is null) return;
        Game game = Game.Current;

        ParallaxCameraMetrics metrics = ParallaxCameraCache.Get(this);
        if (!metrics.HasCamera) return;

        if (!_canvasItemRid.IsValid)
            _canvasItemRid = GetCanvasItem();

        Vector2 drawPosition = GetDrawPosition(game, metrics.Center);

        if (_canvasItemRid.IsValid &&
            TryGetCurrentFrameRenderData(out ParallaxFrameRenderData renderData) &&
            renderData.CanDrawDirect)
        {
            DrawRuntimeParallaxDirect(game, in metrics, in renderData, drawPosition, false);
            return;
        }

        float scaleY = GetScaleY(drawPosition.Y);

        RememberDrawState(metrics, drawPosition);
        DrawSetTransform(drawPosition - _origin, 0f, Vector2.One);

        if (!TryCreateDrawContext(
                game, metrics, drawPosition, scaleY, default, false,
                out DrawContext context)) return;

        DrawTiles(context);
    }

    private void DrawRuntimeParallaxDirect(
        Game game,
        in ParallaxCameraMetrics metrics,
        in ParallaxFrameRenderData renderData,
        Vector2 drawPosition,
        bool clearCanvas)
    {
        float scaleY = GetScaleY(drawPosition.Y);

        RememberDrawState(metrics, drawPosition);
        if (clearCanvas)
            RenderingServer.CanvasItemClear(_canvasItemRid);

        var transform = new Transform2D(0f, drawPosition - _origin);
        RenderingServer.CanvasItemAddSetTransform(_canvasItemRid, transform);

        var context = new DrawContext(
            game,
            renderData.Texture,
            renderData,
            true,
            metrics.Center.X,
            metrics.Center.Y,
            drawPosition,
            scaleY,
            GetAxisRange(metrics.Center.X, metrics.Width, drawPosition.X),
            GetAxisRange(metrics.Center.Y, metrics.Height, drawPosition.Y),
            FullSource);

        DrawTiles(context);
    }

    private bool TryCreateDrawContext(
        Game game,
        in ParallaxCameraMetrics metrics,
        Vector2 drawPosition,
        float scaleY,
        in ParallaxFrameRenderData renderData,
        bool useDirectRendering,
        out DrawContext context)
    {
        Texture2D? texture = CurrentFrameTexture();
        if (texture is null)
        {
            context = default;
            return false;
        }

        Rect2 fullSource = FullSource;
        context = new DrawContext(
            game,
            texture,
            renderData,
            useDirectRendering,
            metrics.Center.X,
            metrics.Center.Y,
            drawPosition,
            scaleY,
            GetAxisRange(metrics.Center.X, metrics.Width, drawPosition.X),
            GetAxisRange(metrics.Center.Y, metrics.Height, drawPosition.Y),
            fullSource);
        return true;
    }

    private bool TryGetCurrentFrameRenderData(out ParallaxFrameRenderData renderData)
    {
        if (_frameRenderData is not null && (uint)FrameIndex < (uint)_frameRenderData.Length)
        {
            renderData = _frameRenderData[FrameIndex];
            return true;
        }

        if (FrameIndex == 0 && _singleFrameRenderData.CanDrawDirect)
        {
            renderData = _singleFrameRenderData;
            return true;
        }

        Texture2D? texture = CurrentFrameTexture();
        if (texture is null)
        {
            renderData = default;
            return false;
        }

        renderData = ParallaxFrameRenderData.Create(texture);
        return true;
    }

    private void DrawTiles(in DrawContext context)
    {
        if (VerticalTiled)
            DrawVerticallyTiled(context);
        else if (HorizontalTiled)
            DrawHorizontallyTiled(context);
        else
            DrawTile(context, 0f, 0f, context.FullSource);
    }

    private Vector2 GetDrawPosition(Game game, Vector2 cameraCenter) => new(
        GetDrawX(game, cameraCenter.X, _factorX) + _drawOffsetX,
        GetDrawY(game, cameraCenter.Y, _factorY) + _drawOffsetY);

    private float GetDrawX(Game game, float cameraX, float factor) =>
        GetParallaxPosition(cameraX, game.Stage.BackgroundDistanceX, factor, _origin.X);

    private float GetDrawY(Game game, float cameraY, float factor) =>
        GetParallaxPosition(cameraY, game.Stage.BackgroundDistanceY, factor, _origin.Y);

    private static float GetParallaxPosition(float camera, float distance, float factor, float origin) =>
        MathF.Floor((camera + distance) * (1f - factor)) + origin - distance;

    private float GetScaleY(float drawY)
    {
        float target = ScaleTargetY;
        if (float.IsNaN(target) || target < 0f || Height == 0) return 1f;
        return Mathf.Clamp((target - drawY) / Height, -1f, 1f);
    }

    private static AxisRange GetAxisRange(float cameraPosition, float cameraSize, float drawPosition)
    {
        const float buffer = Room.CameraHorizontalBuffer;
        return new AxisRange(
            cameraPosition - buffer - drawPosition,
            cameraPosition + cameraSize + buffer - drawPosition);
    }

    private void RememberDrawState(in ParallaxCameraMetrics metrics, Vector2 position)
    {
        LastDrawPosition = position;
        _drawPosition = position;
        _drawnCameraPose = metrics.Pose;
    }

    private Texture2D? CurrentFrameTexture()
    {
        if (_frameTextures is not null && (uint)FrameIndex < (uint)_frameTextures.Length)
            return _frameTextures[FrameIndex];

        return FrameIndex == 0
            ? _frameTexture
            : _frames?.GetFrameTexture(FramesAnimationStringName, FrameIndex);
    }

    private void DrawVerticallyTiled(in DrawContext context)
    {
        float step = Height * context.ScaleY;
        (int first, int last) = GetVerticalTileRange(context.Vertical, step);
        Rect2 source = FullSource;

        for (int k = first; k <= last; k++)
        {
            float anchorY = k * step;
            if (HorizontalTiled)
                DrawTiledHorizontal(context, source, 0f, anchorY);
            else
                DrawTile(context, 0f, anchorY, source);
        }
    }

    private void DrawHorizontallyTiled(in DrawContext context)
    {
        if (_lineHeight <= 0f)
        {
            if (DeformationData is not null)
                DrawDeformedLines(context);
            else
                DrawTiledHorizontal(context, FullSource, 0f, 0f);

            return;
        }

        if (UsesLineScrollShader && context.UseDirectRendering)
        {
            var drawParams = new LineScrollDrawParams(
                _canvasItemRid,
                context.Game,
                context.RenderData.AtlasParams,
                context.RenderData.TextureRid,
                Width,
                Height,
                _origin.X,
                _factorX,
                _lineFactorX,
                _lineHeight,
                _drawOffsetX,
                context.CameraX,
                context.DrawPosition.X,
                context.ScaleY,
                context.Horizontal.Min,
                context.Horizontal.Max);
            if (_lineScroll.TryDraw(this, in drawParams))
                return;
        }

        DrawLines(context);
    }

    private void DrawLines(in DrawContext context)
    {
        float lineHeight = _lineHeight;
        float linesTotal = Height / lineHeight;
        var linesCount = (int)MathF.Ceiling(linesTotal);
        if (linesCount == 0) return;

        float factorStep = (_lineFactorX - _factorX) / linesTotal;
        float scaledLineHeight = lineHeight * MathF.Abs(context.ScaleY);
        int flip = Mathf.Sign(context.ScaleY);

        for (var i = 0; i < linesCount; i++)
            if (!TryDrawLine(in context, i, linesCount, flip, scaledLineHeight, lineHeight, factorStep))
                break;
    }

    private bool TryDrawLine(
        in DrawContext context,
        int i,
        int linesCount,
        int flip,
        float scaledLineHeight,
        float lineHeight,
        float factorStep)
    {
        (int j, float anchorY) = GetLineSlot(i, linesCount, flip, scaledLineHeight);

        float sourceY = j * lineHeight;
        float sourceHeight = MathF.Min(lineHeight, Height - sourceY);
        if (sourceHeight <= 0f) return false;

        float gradient = linesCount > 1 ? (float)j / (linesCount - 1) : 0f;
        float anchorX = GetDrawX(context.Game, context.CameraX, _factorX + j * factorStep)
                        + MathF.Floor(_drawOffsetX * gradient)
                        - context.DrawPosition.X
                        + GetDeformationShift(context, anchorY, scaledLineHeight);

        DrawTiledHorizontal(context, new Rect2(0f, sourceY, Width, sourceHeight), anchorX, anchorY);
        return true;
    }

    private void DrawDeformedLines(in DrawContext context)
    {
        int linesCount = Height;
        float lineHeight = MathF.Abs(context.ScaleY);
        int flip = Mathf.Sign(context.ScaleY);

        for (var i = 0; i < linesCount; i++)
        {
            (int j, float anchorY) = GetLineSlot(i, linesCount, flip, lineHeight);
            float shift = GetDeformationShift(context, anchorY, lineHeight);

            DrawTiledHorizontal(context, new Rect2(0f, j, Width, 1f), shift, anchorY);
        }
    }

    private static (int SourceIndex, float AnchorY) GetLineSlot(int i, int linesCount, int flip, float lineHeight)
    {
        if (flip > 0) return (i, i * lineHeight);

        int fromEnd = linesCount - 1 - i;
        return (fromEnd, -fromEnd * lineHeight);
    }

    private float GetDeformationShift(in DrawContext context, float lineAnchorY, float lineHeight)
    {
        float lineBottomY = context.DrawPosition.Y + lineAnchorY + lineHeight;
        int[]? deformation = SelectDeformation(lineBottomY);
        if (deformation is null || deformation.Length == 0) return 0f;

        return SampleDeformationShift(
            deformation,
            _deformationOffset,
            context.CameraY,
            DeformationFactor,
            context.DrawPosition.Y,
            lineAnchorY);
    }

    private int[]? SelectDeformation(float lineBottomY)
    {
        float? waterLevel = Room.HasCurrent ? Room.Current.WaterLevel : null;
        if (waterLevel is null) return _deformationDataA ?? _deformationDataB;
        return lineBottomY >= waterLevel ? _deformationDataB : _deformationDataA;
    }

    private void DrawTiledHorizontal(in DrawContext context, Rect2 source, float anchorX, float anchorY)
    {
        float step = source.Size.X;
        (int first, int last) = GetTileRange(context.Horizontal.Min - anchorX, context.Horizontal.Max - anchorX, step);
        if (first > last) return;

        DrawRectStrip(in context, anchorX, anchorY, source, first, last, step);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void DrawTile(in DrawContext context, float positionX, float positionY, Rect2 source) =>
        DrawRectStrip(in context, positionX, positionY, source, 0, 0, source.Size.X);

    private void DrawRectStrip(
        in DrawContext context,
        float anchorX,
        float anchorY,
        Rect2 source,
        int first,
        int last,
        float step)
    {
        float destinationHeight = source.Size.Y * context.ScaleY;
        if (destinationHeight == 0f) return;

        bool isFullSource = source == context.FullSource;
        if (context.UseDirectRendering)
        {
            ParallaxFrameRenderData renderData = context.RenderData;
            if (!renderData.IsAtlas && isFullSource)
            {
                for (int k = first; k <= last; k++)
                {
                    var destination = new Rect2(anchorX + k * step, anchorY, step, destinationHeight);
                    RenderingServer.CanvasItemAddTextureRect(_canvasItemRid, destination, renderData.TextureRid);
                }
            }
            else
            {
                var sourceRect = new Rect2(
                    renderData.RegionOffset.X + source.Position.X,
                    renderData.RegionOffset.Y + source.Position.Y,
                    step,
                    source.Size.Y);
                for (int k = first; k <= last; k++)
                {
                    var destination = new Rect2(anchorX + k * step, anchorY, step, destinationHeight);
                    RenderingServer.CanvasItemAddTextureRectRegion(
                        _canvasItemRid, destination, renderData.TextureRid, sourceRect);
                }
            }

            return;
        }

        if (isFullSource)
            for (int k = first; k <= last; k++)
            {
                var destination = new Rect2(anchorX + k * step, anchorY, step, destinationHeight);
                DrawTextureRect(context.Texture, destination, false);
            }
        else
            for (int k = first; k <= last; k++)
            {
                var destination = new Rect2(anchorX + k * step, anchorY, step, destinationHeight);
                DrawTextureRectRegion(context.Texture, destination, source);
            }
    }

    private static (int First, int Last) GetTileRange(float min, float max, float step)
    {
        if (!float.IsFinite(step) || step <= 0f) return (0, -1);

        int first = (int)MathF.Floor((min - step) / step) + 1;
        int last = (int)MathF.Ceiling(max / step) - 1;
        return (first, last);
    }

    private static (int First, int Last) GetVerticalTileRange(AxisRange limits, float step) =>
        step >= 0f
            ? GetTileRange(limits.Min, limits.Max, step)
            : GetTileRange(-limits.Max, -limits.Min, -step);

    private readonly record struct AxisRange(float Min, float Max);

    private readonly record struct DrawContext(
        Game Game,
        Texture2D Texture,
        ParallaxFrameRenderData RenderData,
        bool UseDirectRendering,
        float CameraX,
        float CameraY,
        Vector2 DrawPosition,
        float ScaleY,
        AxisRange Horizontal,
        AxisRange Vertical,
        Rect2 FullSource);
}
