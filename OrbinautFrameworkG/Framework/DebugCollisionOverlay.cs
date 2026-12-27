using Framework.GameObjects;
using Framework.Objects;
using Framework.Player;
using Framework.Rooms;
using Godot;

namespace Framework;

public sealed partial class DebugCollisionOverlay : Node2D
{
    private const float OutlineWidth = 1f;
    private const float CenterMarkerSize = 1f;

    private static readonly Color ColorYellow = new(1f, 1f, 0f);
    private static readonly Color ColorFuchsia = new(1f, 0f, 1f);
    private static readonly Color ColorRed = new(1f, 0f, 0f);
    private static readonly Color ColorAqua = new(0f, 1f, 1f);

    public override void _Draw()
    {
        if (!Game.Current.DebugCollision) return;

        Room room = Room.Current;
        int count = room.ActiveObjectCount;
        for (var i = 0; i < count; i++)
        {
            IGameObject gameObject = room.GetActiveObject(i);
            if (!gameObject.IsAlive || gameObject.IsInactive || !gameObject.Visible) continue;

            switch (gameObject)
            {
                case PlayerNode player: DrawPlayer(player); break;
                case HelixPole helix: DrawHelixPole(helix); break;
                case { IsSolid: true }: DrawBoundingBox(gameObject.GetBoundingBox(), ColorYellow); break;
                case Enemy enemy: DrawBoundingBox(enemy.GetBoundingBox(), ColorRed); break;
                default: DrawBoundingBox(gameObject.GetBoundingBox(), ColorFuchsia); break;
            }
        }
    }

    /// <summary>
    ///     Computes the floored pixel rectangle corresponding to the bounds <c>[left, right) x [top, bottom)</c>.
    /// </summary>
    public static Rect2 GetFlooredOutlineRect(float left, float top, float right, float bottom)
    {
        float drawLeft = MathF.Floor(left);
        float drawTop = MathF.Floor(top);
        float width = MathF.Floor(right) - drawLeft;
        float height = MathF.Floor(bottom) - drawTop;
        return new Rect2(drawLeft, drawTop, width, height);
    }

    private void DrawPlayer(PlayerNode player)
    {
        DrawFlooredOutline(
            player.Position.X - player.RadiusWall,
            player.Position.Y - player.RadiusY,
            player.Position.X + player.RadiusWall,
            player.Position.Y + player.RadiusY,
            ColorYellow);

        player.GetCollisionBounds(
            false, out int maskLeft, out int maskTop, out int maskRight, out int maskBottom);
        DrawFlooredOutline(maskLeft, maskTop, maskRight + 1, maskBottom + 1, ColorFuchsia);

        if (player.IsExtraHitboxActive())
        {
            player.GetCollisionBounds(
                true, out int extraLeft, out int extraTop, out int extraRight, out int extraBottom);
            DrawFlooredOutline(extraLeft, extraTop, extraRight + 1, extraBottom + 1, ColorAqua);
        }

        DrawRect(
            new Rect2(
                MathF.Floor(player.Position.X),
                MathF.Floor(player.Position.Y),
                CenterMarkerSize,
                CenterMarkerSize),
            ColorAqua);
    }

    private void DrawHelixPole(HelixPole helix)
    {
        helix.GetHitboxBounds(out float left, out float top, out float right, out float bottom);
        DrawFlooredOutline(left, top, right, bottom, ColorFuchsia);
    }

    private void DrawBoundingBox(Rect2 boundingBox, Color color)
    {
        if (boundingBox.Size.X <= 0f || boundingBox.Size.Y <= 0f) return;

        DrawFlooredOutline(
            boundingBox.Position.X,
            boundingBox.Position.Y,
            boundingBox.End.X,
            boundingBox.End.Y,
            color);
    }

    private void DrawFlooredOutline(float left, float top, float right, float bottom, Color color)
    {
        Rect2 rect = GetFlooredOutlineRect(left, top, right, bottom);
        float width = rect.Size.X;
        float height = rect.Size.Y;
        if (width <= 0f || height <= 0f) return;

        float drawLeft = rect.Position.X;
        float drawTop = rect.Position.Y;

        if (width <= OutlineWidth || height <= OutlineWidth)
        {
            DrawRect(rect, color);
            return;
        }

        DrawRect(new Rect2(drawLeft, drawTop, width, OutlineWidth), color);
        DrawRect(new Rect2(drawLeft, drawTop + height - OutlineWidth, width, OutlineWidth), color);

        float innerHeight = height - OutlineWidth * 2f;
        if (innerHeight <= 0f) return;

        DrawRect(new Rect2(drawLeft, drawTop + OutlineWidth, OutlineWidth, innerHeight), color);
        DrawRect(new Rect2(drawLeft + width - OutlineWidth, drawTop + OutlineWidth, OutlineWidth, innerHeight), color);
    }
}
