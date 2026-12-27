using Framework.Collision;
using Framework.Player.Enums;
using Framework.Utilities;
using Godot;

namespace Framework.Player.Collision;

public static class PlayerCollisionAirRegular
{
    private const float RoofMinDistance = -14f;
    private const float FallMaxVelocity = 15.75f;
    private const float FloorClipOffset = 8f;
    private const float MinFloorBounceAngle = MathG.SixteenthCircle;
    private const float MaxFloorBounceAngle = MathG.FifteenSixteenthCircle;

    public static void Update(PlayerNode player)
    {
        Game game = Game.Current;
        TileQuery? tileQuery = player.TileQuery;
        if (tileQuery is null) return;

        Quadrant moveQuadrant = PlayerCollision.GetMovementQuadrant(player.VelocityX, player.VelocityY);

        if ((moveQuadrant != Quadrant.Right &&
             PlayerCollision.ResolveAirWall(player, tileQuery, player.RadiusWall, -1) &&
             moveQuadrant == Quadrant.Left) || (moveQuadrant != Quadrant.Left &&
                                                PlayerCollision.ResolveAirWall(player, tileQuery, player.RadiusWall,
                                                    1) &&
                                                moveQuadrant == Quadrant.Right))
        {
            player.Speed = player.VelocityY;
            return;
        }

        if (moveQuadrant != Quadrant.Down && TryResolveRoofCollision(player, game, tileQuery, moveQuadrant)) return;

        switch (moveQuadrant)
        {
            case Quadrant.Up: return;
            case Quadrant.Down: TryResolveDownwardFloor(player, tileQuery); break;
            default:
            {
                if (player.VelocityY >= 0f)
                    TryResolveHorizontalFloor(player, tileQuery);
                break;
            }
        }
    }

    private static bool TryResolveRoofCollision(
        PlayerNode player,
        Game game,
        TileQuery tileQuery,
        Quadrant moveQuadrant)
    {
        Vector2 position = player.Position;
        TileCheckResult roofData = tileQuery.CheckTwoVerticalExtended(
            position.X - player.RadiusX, position.Y - player.RadiusY,
            position.X + player.RadiusX - 1f, position.Y - player.RadiusY,
            -1, player.SecondaryLayer);

        float roofDistance = roofData.Distance;
        float roofAngle = roofData.Angle;

        switch (roofDistance)
        {
            case <= RoofMinDistance when moveQuadrant == Quadrant.Left &&
                                         game.Rules.PlayerPhysics >= PhysicsSet.S3:
                return PlayerCollision.ResolveAirWall(player, tileQuery, player.RadiusWall, 1);

            case < 0f:
            {
                position.Y -= roofDistance;
                player.Position = position;

                var roofQuadrant = Quadrant.FromAngle(roofAngle);

                if (moveQuadrant == Quadrant.Up &&
                    roofQuadrant.IsHorizontal &&
                    player.Action != PlayerAction.Flight)
                {
                    player.Angle = roofAngle;
                    player.Land();
                    player.Speed = roofAngle < MathF.PI ? -player.VelocityY : player.VelocityY;
                    player.VelocityY = 0f;
                    return true;
                }

                if (player.VelocityY < 0f)
                    player.VelocityY = 0f;

                if (player.Action == PlayerAction.Flight)
                    player.Gravity = PlayerNode.ParameterGravityTailsDown;

                return true;
            }

            default: return false;
        }
    }

    private static void TryResolveDownwardFloor(PlayerNode player, TileQuery tileQuery)
    {
        Vector2 position = player.Position;
        TileCheckResult floorDataLeft = tileQuery.CheckVerticalExtended(
            position.X - player.RadiusX, position.Y + player.RadiusY - 1f,
            1, player.SecondaryLayer);
        TileCheckResult floorDataRight = tileQuery.CheckVerticalExtended(
            position.X + player.RadiusX - 1f, position.Y + player.RadiusY - 1f,
            1, player.SecondaryLayer);

        TileCheckResult floorData = floorDataLeft.Distance > floorDataRight.Distance
            ? new TileCheckResult(floorDataRight.Distance, floorDataRight.Angle)
            : new TileCheckResult(floorDataLeft.Distance, floorDataLeft.Angle);

        float floorDistance = floorData.Distance;
        float floorAngle = floorData.Angle;
        float minClip = -(player.VelocityY + FloorClipOffset);

        if (floorDistance >= 0f ||
            (floorDataLeft.Distance < minClip && floorDataRight.Distance < minClip)) return;

        if (Quadrant.FromAngle(floorAngle) != Quadrant.Down)
        {
            if (player.VelocityY > FallMaxVelocity)
                player.VelocityY = FallMaxVelocity;

            player.Speed = floorAngle < MathF.PI ? -player.VelocityY : player.VelocityY;
            player.VelocityX = 0f;
        }
        else if (floorAngle is > MinFloorBounceAngle and <= MaxFloorBounceAngle)
        {
            player.Speed = floorAngle < MathF.PI ? -player.VelocityY : player.VelocityY;
            player.Speed *= 0.5f;
        }
        else
        {
            player.Speed = player.VelocityX;
            player.VelocityY = 0f;
        }

        ApplyFloorLanding(player, floorDistance, floorAngle);
    }

    private static void TryResolveHorizontalFloor(PlayerNode player, TileQuery tileQuery)
    {
        Vector2 position = player.Position;
        TileCheckResult floorData = tileQuery.CheckTwoVerticalExtended(
            position.X - player.RadiusX, position.Y + player.RadiusY - 1f,
            position.X + player.RadiusX - 1f, position.Y + player.RadiusY - 1f,
            1, player.SecondaryLayer);

        if (floorData.Distance >= 0f) return;

        player.Speed = player.VelocityX;
        player.VelocityY = 0f;

        ApplyFloorLanding(player, floorData.Distance, floorData.Angle);
    }

    private static void ApplyFloorLanding(PlayerNode player, float floorDistance, float floorAngle)
    {
        Vector2 position = player.Position;
        position.Y += floorDistance;
        player.Angle = floorAngle;
        player.Position = position;
        player.Land();
    }
}
