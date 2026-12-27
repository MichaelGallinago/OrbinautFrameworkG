using Framework.Collision;
using Framework.Player.Enums;
using Framework.Utilities;

namespace Framework.Player.Collision;

public static class PlayerCollisionGroundWalls
{
    private const int VerticalWallRawModulus = 64;
    private const float FlatFloorOffset = 8f;
    private const float AngleEpsilon = 1e-4f;
    private const float InvertedAngleMin = MathG.QuarterCircle;
    private const float InvertedAngleMax = MathG.ThreeQuarterCircle;
    private const float RightWallMinAngle = MathG.EighthCircle - AngleEpsilon;
    private const float RightWallMaxAngle = 128f * MathG.DegreesToRadians + AngleEpsilon;
    private const float UpWallMaxAngle = MathG.FiveEighthCircle - AngleEpsilon;
    private const float LeftWallMaxAngle = MathG.SevenEighthCircle - AngleEpsilon;

    public static void Update(PlayerNode player)
    {
        int direction = Math.Sign(player.Speed);
        if (direction == 0) return;

        float angle = player.Angle;
        Game game = Game.Current;
        TileQuery? tileQuery = player.TileQuery;
        if (tileQuery is null) return;

        if (angle is > InvertedAngleMin and <= InvertedAngleMax &&
            (game.Rules.PlayerPhysics < PhysicsSet.SK || MathG.GetAngleRaw(angle) % VerticalWallRawModulus != 0))
            return;

        float yOffset = angle == 0f ? FlatFloorOffset : 0f;
        var angleQuadrant = Quadrant.FromAngle(angle);
        Quadrant wallQuadrant = GetWallCollisionQuadrant(angle);

        float x = player.Position.X + player.VelocityDeltaX;
        float y = player.Position.Y + player.VelocityDeltaY;
        float wallDistance = GetWallDistance(player, tileQuery, wallQuadrant, direction, x, y, yOffset);
        if (wallDistance >= 0f) return;

        ApplyWallCollision(player, angleQuadrant, direction, wallDistance, x, y);
    }

    private static float GetWallDistance(
        PlayerNode player,
        TileQuery tileQuery,
        Quadrant wallQuadrant,
        int direction,
        float x,
        float y,
        float yOffset)
    {
        if (wallQuadrant.IsVertical)
        {
            int checkDir = wallQuadrant == Quadrant.Down ? direction : -direction;
            float sensorX = checkDir < 0 ? x - player.RadiusWall : x + player.RadiusWall - 1f;
            float sensorY = wallQuadrant == Quadrant.Down ? y + yOffset - 1f : y;
            return tileQuery.CheckHorizontal(sensorX, sensorY, checkDir, player.SecondaryLayer, wallQuadrant);
        }

        int verticalDir = wallQuadrant == Quadrant.Left ? direction : -direction;
        float verticalSensorY = verticalDir < 0 ? y - player.RadiusWall : y + player.RadiusWall - 1f;
        return tileQuery.CheckVertical(x, verticalSensorY, verticalDir, player.SecondaryLayer, wallQuadrant);
    }

    private static void ApplyWallCollision(
        PlayerNode player,
        Quadrant angleQuadrant,
        int direction,
        float wallDistance,
        float x,
        float y)
    {
        switch (angleQuadrant)
        {
            case Quadrant.Down:
                player.SetVelocityDeltaX(x + direction * wallDistance - player.Position.X);
                player.Speed = 0f;
                if (player.Facing == direction && player.Animation != PlayerAnimation.Spin)
                    player.SetPushAnimationBy = player;
                break;

            case Quadrant.Right:
                player.SetVelocityDeltaY(y - direction * wallDistance - player.Position.Y);
                break;

            case Quadrant.Up:
                player.SetVelocityDeltaX(x - direction * wallDistance - player.Position.X);
                player.Speed = 0f;
                if (player.Facing == direction && player.Animation != PlayerAnimation.Spin)
                    player.SetPushAnimationBy = player;
                break;

            default:
                player.SetVelocityDeltaY(y + direction * wallDistance - player.Position.Y);
                break;
        }
    }

    private static Quadrant GetWallCollisionQuadrant(float angle) => angle switch
    {
        >= RightWallMinAngle and <= RightWallMaxAngle => Quadrant.Right,
        > RightWallMaxAngle and < UpWallMaxAngle => Quadrant.Up,
        >= UpWallMaxAngle and < LeftWallMaxAngle => Quadrant.Left,
        _ => Quadrant.Down
    };
}
