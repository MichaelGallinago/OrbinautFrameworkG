using System.Diagnostics.CodeAnalysis;
using Framework.Animations;
using Framework.GameObjects;
using Framework.Utilities;
using Godot;

namespace Framework.Background;

[Tool]
[EditorRedraw(EditorRedrawTriggers.Transform | EditorRedrawTriggers.Visibility)]
public sealed partial class Parallax
{
    private static readonly Vector2 DefaultPreviewBounds = new(4096f, 1024f);

    [Export]
    private Vector2 PreviewBounds
    {
        get;
        set
        {
            field = value;
            this.QueueRedrawInEditor();
        }
    } = DefaultPreviewBounds;

    private void DrawEditorPreview()
    {
        if (!Visible) return;
        if (!TryGetFirstFrame(out Texture2D? texture)) return;

        Vector2 size = texture.GetSize();
        if (size.X <= 0f || size.Y <= 0f) return;

        GetRoomBounds(out float roomWidth, out float roomHeight);

        (float startX, float endX) = GetTileRange(HorizontalTiled, Position.X, size.X, roomWidth);
        (float startY, float endY) = GetTileRange(VerticalTiled, Position.Y, size.Y, roomHeight);

        DrawTilesPreview(texture, size, startX, endX, startY, endY);
    }

    private bool TryGetFirstFrame([NotNullWhen(true)] out Texture2D? texture)
    {
        texture = null;
        if (Frames is null) return false;

        StringName animation = Animator.DefaultAnimationName;
        if (!Frames.HasAnimation(animation) || Frames.GetFrameCount(animation) == 0) return false;

        texture = Frames.GetFrameTexture(animation, 0);
        return texture is not null;
    }

    private static (float Start, float End) GetTileRange(bool tiled, float position, float tileSize, float roomSize)
    {
        if (!tiled) return (0f, tileSize);

        float tilesBefore = Mathf.Max(0f, Mathf.Ceil(position / tileSize));
        return (-tilesBefore * tileSize, roomSize - position);
    }

    private void DrawTilesPreview(Texture2D texture, Vector2 size, float startX, float endX, float startY, float endY)
    {
        for (float y = startY; y < endY; y += size.Y)
        for (float x = startX; x < endX; x += size.X)
            DrawTexture(texture, new Vector2(x, y));
    }

    private void GetRoomBounds(out float width, out float height)
    {
        width = PreviewBounds.X > 0f ? PreviewBounds.X : DefaultPreviewBounds.X;
        height = PreviewBounds.Y > 0f ? PreviewBounds.Y : DefaultPreviewBounds.Y;
    }
}
