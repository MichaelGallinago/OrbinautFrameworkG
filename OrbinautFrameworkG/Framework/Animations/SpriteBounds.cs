using System.Runtime.CompilerServices;
using Godot;

namespace Framework.Animations;

public static class SpriteBounds
{
    /// <summary>
    ///     The "no sprite" marker: a rect at <paramref name="position" /> with a negative size.
    /// </summary>
    /// <param name="position">The position of the empty rect.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Rect2 Empty(Vector2 position) => new(position.X, position.Y, -1f, -1f);

    /// <summary>
    ///     Calculates the local bounding rectangle of a sprite.
    /// </summary>
    /// <param name="centred">Whether the sprite origin is centred within its size.</param>
    /// <param name="offset">The position offset of the sprite.</param>
    /// <param name="size">The dimensions of the sprite.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Rect2 LocalRect(bool centered, Vector2 offset, Vector2 size) =>
        centered ? new Rect2(offset - size * 0.5f, size) : new Rect2(offset, size);

    /// <summary>
    ///     Transforms a sprite's local rect to a world rect: scaled, then shifted by <paramref name="offset" />
    ///     and <paramref name="position" />. Negative scales and sizes are normalised.
    /// </summary>
    /// <param name="position">The world position of the sprite.</param>
    /// <param name="local">The local bounding rectangle to transform.</param>
    /// <param name="offset">The additional position offset.</param>
    /// <param name="scale">The horizontal and vertical scale factors.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Rect2 ToWorldRect(Vector2 position, Rect2 local, Vector2 offset, Vector2 scale) =>
        ToWorldRect(position + offset, local, scale);

    /// <summary>
    ///     Transforms a sprite's local rect to a world rect: scaled, then shifted by <paramref name="position" />.
    ///     Negative scales and sizes are normalised.
    /// </summary>
    /// <param name="position">The world position of the sprite.</param>
    /// <param name="local">The local bounding rectangle to transform.</param>
    /// <param name="scale">The horizontal and vertical scale factors.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Rect2 ToWorldRect(Vector2 position, Rect2 local, Vector2 scale)
    {
        float positionX = local.Position.X;
        float positionY = local.Position.Y;
        float scaledStartX = positionX * scale.X;
        float scaledStartY = positionY * scale.Y;
        float scaledEndX = (positionX + local.Size.X) * scale.X;
        float scaledEndY = (positionY + local.Size.Y) * scale.Y;

        float left = position.X + MathF.Min(scaledStartX, scaledEndX);
        float right = position.X + MathF.Max(scaledStartX, scaledEndX);
        float top = position.Y + MathF.Min(scaledStartY, scaledEndY);
        float bottom = position.Y + MathF.Max(scaledStartY, scaledEndY);

        return new Rect2(left, top, right - left, bottom - top);
    }
}
