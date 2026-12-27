using Framework.Animations;
using Godot;

namespace Framework.Objects;

public static class TiledSpriteDrawer
{
    private const float MinScale = 0.0001f;
    private const float FullTileEpsilon = 0.001f;

    public static void DrawTiled(CanvasItem canvas, SpriteFrames? frames, int frameIndex, Vector2 scale)
    {
        Texture2D? texture = ResolveTexture(frames, frameIndex);
        if (texture is null) return;

        Vector2 absoluteScale = new(MathF.Abs(scale.X), MathF.Abs(scale.Y));
        if (absoluteScale.X < MinScale || absoluteScale.Y < MinScale) return;

        canvas.DrawSetTransform(Vector2.Zero, 0f, new Vector2(1f / absoluteScale.X, 1f / absoluteScale.Y));
        Vector2 offset = OriginSpriteFrames.GetCenterOffset(frames);
        DrawTileGrid(canvas, texture, absoluteScale, offset);
    }

    private static Texture2D? ResolveTexture(SpriteFrames? frames, int frameIndex)
    {
        if (frames is null || !frames.HasAnimation(Animator.DefaultAnimationName)) return null;

        int maxFrames = frames.GetFrameCount(Animator.DefaultAnimationName);
        if (maxFrames <= 0) return null;

        int clampedFrame = Math.Clamp(frameIndex, 0, maxFrames - 1);
        return frames.GetFrameTexture(Animator.DefaultAnimationName, clampedFrame);
    }

    private static void DrawTileGrid(CanvasItem canvas, Texture2D texture, Vector2 absoluteScale, Vector2 offset)
    {
        Vector2 textureSize = new(texture.GetWidth(), texture.GetHeight());
        Vector2 totalSize = textureSize * absoluteScale;
        Vector2 start = -totalSize * 0.5f;
        Vector2 end = start + totalSize;

        var tilesX = (int)MathF.Ceiling(absoluteScale.X);
        var tilesY = (int)MathF.Ceiling(absoluteScale.Y);

        for (var row = 0; row < tilesY; row++)
        {
            float y = start.Y + row * textureSize.Y;
            float remainingHeight = MathF.Min(textureSize.Y, end.Y - y);
            if (remainingHeight <= 0f) break;

            DrawTileRow(canvas, texture, textureSize, start.X, end.X, tilesX, y, remainingHeight, offset);
        }
    }

    private static void DrawTileRow(
        CanvasItem canvas,
        Texture2D texture,
        Vector2 textureSize,
        float startX,
        float endX,
        int tilesX,
        float y,
        float remainingHeight,
        Vector2 offset)
    {
        for (var column = 0; column < tilesX; column++)
        {
            float x = startX + column * textureSize.X;
            float remainingWidth = MathF.Min(textureSize.X, endX - x);
            if (remainingWidth <= 0f) break;

            Vector2 drawPosition = new(x + offset.X, y + offset.Y);
            DrawTile(canvas, texture, drawPosition, new Vector2(remainingWidth, remainingHeight), textureSize);
        }
    }

    private static void DrawTile(
        CanvasItem canvas, Texture2D texture, Vector2 drawPosition, Vector2 tileSize, Vector2 textureSize)
    {
        if (MathF.Abs(tileSize.X - textureSize.X) < FullTileEpsilon &&
            MathF.Abs(tileSize.Y - textureSize.Y) < FullTileEpsilon)
        {
            canvas.DrawTexture(texture, drawPosition);
            return;
        }

        var rect = new Rect2(drawPosition, tileSize);
        var sourceRect = new Rect2(Vector2.Zero, tileSize);
        canvas.DrawTextureRectRegion(texture, rect, sourceRect);
    }
}
