using System.Runtime.CompilerServices;
using Framework.Collision;
using Framework.Player.Enums;
using Framework.Utilities;
using Godot;

namespace Framework.Player.Collision;

public static class PlayerCollision
{
    /// <summary>
    ///     Performs bounding box collision test between the player and an axis-aligned bounding box.
    /// </summary>
    /// <param name="player">The player instance to test.</param>
    /// <param name="useExtraMask">Whether to use the extra mask or standard mask.</param>
    /// <param name="left">Left boundary of the target object.</param>
    /// <param name="top">Top boundary of the target object.</param>
    /// <param name="right">Right boundary of the target object.</param>
    /// <param name="bottom">Bottom boundary of the target object.</param>
    /// <returns>True if the player intersects the bounding box; otherwise, false.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool CollisionPlayer(
        PlayerNode player, bool useExtraMask, float left, float top, float right, float bottom)
    {
        if (!player.InteractFlag || player.State == PlayerState.Hurt || player.State >= PlayerState.ManualNoInteract)
            return false;

        player.GetCollisionBounds(
            useExtraMask, out int playerLeft, out int playerTop, out int playerRight, out int playerBottom);

        var objectLeft = (int)MathF.Floor(left);
        var objectTop = (int)MathF.Floor(top);
        int objectRight = (int)MathF.Floor(right) - 1;
        int objectBottom = (int)MathF.Floor(bottom) - 1;

        bool result = playerLeft <= objectRight &&
                      playerRight >= objectLeft &&
                      playerTop <= objectBottom &&
                      playerBottom >= objectTop;

        if (result)
            player.InteractFlag = false;

        return result;
    }

    public static Quadrant GetMovementQuadrant(float velocityX, float velocityY) =>
        Quadrant.FromAngle(MathG.GetVectorRounded(velocityX, velocityY));

    public static bool ResolveAirWall(PlayerNode player, TileQuery tileQuery, float radius, int direction)
    {
        Vector2 position = player.Position;
        float sensorX = direction < 0 ? position.X - radius : position.X + radius - 1f;
        float wallDistance = tileQuery.CheckHorizontal(sensorX, position.Y, direction, player.SecondaryLayer);
        if (wallDistance >= 0f) return false;

        position.X += direction * wallDistance;
        player.Position = position;
        player.VelocityX = 0f;
        return true;
    }
}
