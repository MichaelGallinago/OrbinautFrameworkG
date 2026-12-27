using Framework.Collision;
using Framework.Player.Enums;
using Framework.Utilities;
using Godot;

namespace Framework.Player.Collision;

public static class PlayerCollisionGroundFloor
{
    private const float MinTolerance = 4f;
    private const float MaxTolerance = 14f;
    private const float AngleEpsilon = 1e-4f;
    private const float SnapMinDifference = MathG.EighthCircle - AngleEpsilon;
    private const float SnapMaxDifference = MathG.ThreeEighthCircle + AngleEpsilon;

    public static void Update(PlayerNode player)
    {
        if (player.OnObject is not null && player.OnObject.IsAlive) return;

        Game game = Game.Current;
        TileQuery? tileQuery = player.TileQuery;
        if (tileQuery is null) return;

        var angleQuadrant = Quadrant.FromAngle(player.Angle);
        TileCheckResult floorData = QueryFloor(player, tileQuery, angleQuadrant);

        float floorDistance = floorData.Distance;
        float floorAngle = floorData.Angle;

        if (game.Rules.PlayerPhysics >= PhysicsSet.S2 || game.Rules.BetterAngleSnap)
            floorAngle = SnapAngle(player.Angle, floorAngle);

        player.FloorAngleSide = floorData.Point == 1 ? -1 : 1;

        if (TryDetachFromFloor(player, game, angleQuadrant, floorData, floorAngle)) return;

        if (floorDistance < -MaxTolerance) return;

        player.Angle = floorAngle;
        player.Position = angleQuadrant.ApplyOffset(player.Position, floorDistance);
    }

    private static TileCheckResult QueryFloor(PlayerNode player, TileQuery tileQuery, Quadrant angleQuadrant)
    {
        Vector2 position = player.Position;
        return angleQuadrant switch
        {
            Quadrant.Down => tileQuery.CheckTwoVerticalExtended(
                position.X - player.RadiusX, position.Y + player.RadiusY - 1f,
                position.X + player.RadiusX - 1f, position.Y + player.RadiusY - 1f,
                1, player.SecondaryLayer, angleQuadrant),
            Quadrant.Right => tileQuery.CheckTwoHorizontalExtended(
                position.X + player.RadiusY - 1f, position.Y + player.RadiusX - 1f,
                position.X + player.RadiusY - 1f, position.Y - player.RadiusX,
                1, player.SecondaryLayer, angleQuadrant),
            Quadrant.Up => tileQuery.CheckTwoVerticalExtended(
                position.X + player.RadiusX - 1f, position.Y - player.RadiusY,
                position.X - player.RadiusX, position.Y - player.RadiusY,
                -1, player.SecondaryLayer, angleQuadrant),
            _ => tileQuery.CheckTwoHorizontalExtended(
                position.X - player.RadiusY, position.Y - player.RadiusX,
                position.X - player.RadiusY, position.Y + player.RadiusX - 1f,
                -1, player.SecondaryLayer, angleQuadrant)
        };
    }

    private static bool TryDetachFromFloor(
        PlayerNode player, Game game, Quadrant angleQuadrant, TileCheckResult floorData, float floorAngle)
    {
        if (player.StickToConvex) return false;

        float speed = angleQuadrant.IsVertical ? player.VelocityX : player.VelocityY;
        float tolerance = game.Rules.PlayerPhysics < PhysicsSet.S2
            ? MaxTolerance
            : Math.Min(MinTolerance + Math.Abs(MathF.Floor(speed)), MaxTolerance);

        if (!floorAngle.IsExactlyEqual(floorData.Angle) && game.Rules.BetterAngleSnap)
            tolerance = 0f;

        if (floorData.Distance <= tolerance) return false;

        player.SetPushAnimationBy = null;
        player.IsGrounded = false;

        if (player.Animation != PlayerAnimation.Flip)
            player.Animator?.Restart();

        return true;
    }

    private static float SnapAngle(float currentAngle, float angle)
    {
        if (angle.IsExactlyEqual(TileQuery.EmptyAngle)) return angle;

        float difference = Math.Abs(currentAngle % MathF.PI - angle % MathF.PI);
        if (difference is < SnapMinDifference or > SnapMaxDifference) return angle;

        float value = (currentAngle + AngleEpsilon) / MathG.QuarterCircle;
        angle = MathF.Round(value, MidpointRounding.AwayFromZero) % Quadrant.Count * MathG.QuarterCircle;

        return angle;
    }
}
