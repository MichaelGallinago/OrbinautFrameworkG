using Framework.Collision;
using Framework.Player.Enums;
using Framework.Utilities;
using Godot;

namespace Framework.Player.Collision;

public static class PlayerCollisionAirGlide
{
    private const float RoofMinDistance = -14f;
    private const float GroundMaxDistance = 14f;
    private const float ClimbMaxDistance = 12f;
    private const int GroundLockTimerGlideLand = 16;

    public static void Update(PlayerNode player)
    {
        Game game = Game.Current;
        TileQuery? tileQuery = player.TileQuery;
        if (tileQuery is null) return;

        Quadrant moveQuadrant = PlayerCollision.GetMovementQuadrant(player.VelocityX, player.VelocityY);
        float climbY = player.Position.Y;

        var collisionWall = false;
        var collisionFloor = false;

        if (moveQuadrant != Quadrant.Right &&
            PlayerCollision.ResolveAirWall(player, tileQuery, player.RadiusX, -1))
            collisionWall = true;

        if (moveQuadrant != Quadrant.Left &&
            PlayerCollision.ResolveAirWall(player, tileQuery, player.RadiusX, 1))
            collisionWall = true;

        if (moveQuadrant != Quadrant.Down)
            HandleRoofCollision(player, game, tileQuery, moveQuadrant, ref collisionWall);

        if (moveQuadrant != Quadrant.Up && HandleFloorCollision(player, tileQuery, out collisionFloor)) return;

        if (collisionFloor)
            ResolveFloorLanding(player, game);
        else if (collisionWall && player.GlideState == GlideState.Air)
            TryAttachWallClimb(player, game, tileQuery, climbY);
    }

    private static void HandleRoofCollision(
        PlayerNode player,
        Game game,
        TileQuery tileQuery,
        Quadrant moveQuadrant,
        ref bool collisionWall)
    {
        float roofDistance = tileQuery.CheckTwoVertical(
            player.Position.X - player.RadiusX, player.Position.Y - player.RadiusY,
            player.Position.X + player.RadiusX - 1f, player.Position.Y - player.RadiusY,
            -1, player.SecondaryLayer);

        switch (roofDistance)
        {
            case <= RoofMinDistance when moveQuadrant == Quadrant.Left && game.Rules.PlayerPhysics >= PhysicsSet.S3:
                if (PlayerCollision.ResolveAirWall(player, tileQuery, player.RadiusWall, 1))
                    collisionWall = true;
                break;
            case < 0f:
            {
                player.Position = new Vector2(player.Position.X, player.Position.Y - roofDistance);

                if (player.VelocityY < 0f || moveQuadrant == Quadrant.Up)
                    player.VelocityY = 0f;
                break;
            }
        }
    }

    private static bool HandleFloorCollision(PlayerNode player, TileQuery tileQuery, out bool collisionFloor)
    {
        collisionFloor = false;

        TileCheckResult floorData = tileQuery.CheckTwoVerticalExtended(
            player.Position.X - player.RadiusX, player.Position.Y + player.RadiusY - 1f,
            player.Position.X + player.RadiusX - 1f, player.Position.Y + player.RadiusY - 1f,
            1, player.SecondaryLayer);

        float floorDistance = floorData.Distance;
        float floorAngle = floorData.Angle;

        if (player.GlideState == GlideState.Ground)
        {
            if (floorDistance > GroundMaxDistance)
            {
                player.ReleaseGlide(0);
            }
            else
            {
                player.Position = new Vector2(player.Position.X, player.Position.Y + floorDistance);
                player.Angle = floorAngle;
            }

            return true;
        }

        if (floorDistance >= 0f) return false;

        player.Position = new Vector2(player.Position.X, player.Position.Y + floorDistance);
        player.Angle = floorAngle;
        player.VelocityY = 0f;
        collisionFloor = true;

        return false;
    }

    private static void ResolveFloorLanding(PlayerNode player, Game game)
    {
        var floorQuadrant = Quadrant.FromAngle(player.Angle);

        switch (player.GlideState)
        {
            case GlideState.Air when floorQuadrant == Quadrant.Down:
                player.Animation = PlayerAnimation.GlideGround;
                player.GlideState = GlideState.Ground;
                player.Gravity = 0f;
                break;
            case GlideState.Air:
                player.Speed = player.Angle < MathF.PI ? player.VelocityX : -player.VelocityX;
                player.Land();
                break;
            case GlideState.Fall:
            {
                player.Land();

                if (floorQuadrant == Quadrant.Down)
                {
                    player.Animation = PlayerAnimation.GlideLand;
                    player.GroundLockTimer = GroundLockTimerGlideLand;
                    player.Speed = 0f;
                    player.VelocityX = 0f;
                }
                else
                {
                    player.Speed = player.VelocityX;
                }

                game.Audio?.PlaySfx(player.Sounds.Land);
                break;
            }
        }
    }

    private static void TryAttachWallClimb(PlayerNode player, Game game, TileQuery tileQuery, float climbY)
    {
        int radiusX = player.Facing >= 0 ? (int)(player.RadiusX - 1f) : (int)-player.RadiusX;

        float wallDistance = tileQuery.CheckHorizontal(
            player.Position.X + radiusX, climbY - player.RadiusY, player.Facing,
            player.SecondaryLayer);

        if (wallDistance != 0f)
        {
            int frontOffset = MathF.Sign(radiusX);
            float floorDistance = tileQuery.CheckVertical(
                player.Position.X + radiusX + frontOffset, climbY - player.RadiusY - 1f,
                1, player.SecondaryLayer, Quadrant.Up);

            if (floorDistance is < 0f or >= ClimbMaxDistance)
            {
                player.ReleaseGlide(0);
                return;
            }

            player.Position = new Vector2(player.Position.X, player.Position.Y + floorDistance);
        }

        player.Action = PlayerAction.Climb;
        player.ClimbState = ClimbState.Normal;
        player.Animation = PlayerAnimation.ClimbWall;
        player.ClimbValue = 0;
        player.Speed = 0f;
        player.VelocityY = 0f;
        player.Gravity = 0f;

        game.Audio?.PlaySfx(player.Sounds.Grab);
    }
}
