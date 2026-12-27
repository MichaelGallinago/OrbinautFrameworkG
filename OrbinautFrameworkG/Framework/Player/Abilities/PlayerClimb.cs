using Framework.Animations;
using Framework.Collision;
using Framework.Input;
using Framework.Player.Enums;
using Framework.Utilities;
using Godot;

namespace Framework.Player.Abilities;

public static class PlayerClimb
{
    private const int StepsPerClimbFrame = 4;
    private const int LedgeMoveXFrame1 = 8;
    private const int LedgeMoveYFrame1 = -10;
    private const int LedgeMoveXFrame2 = -8;
    private const int LedgeMoveYFrame2 = -12;
    private const int LedgeDropX = 8;
    private const int LedgeDropY = 4;
    private const int LedgeWallNudgeX = 3;
    private const int LedgeWallNudgeY = -4;
    private const float LedgeMaxWallDistance = 4f;
    private const float JumpVelocityX = 3.5f;

    public static void Update(PlayerNode player)
    {
        if (player.Action != PlayerAction.Climb) return;

        Game game = Game.Current;

        switch (player.ClimbState)
        {
            case ClimbState.Normal:
                TileQuery? tileQuery = player.TileQuery;
                if (tileQuery is not null)
                    UpdateNormal(player, game, tileQuery);
                break;

            case ClimbState.Ledge: UpdateLedge(player, game); break;
        }
    }

    private static void UpdateNormal(PlayerNode player, Game game, TileQuery tileQuery)
    {
        if (!player.Position.X.IsExactlyEqual(player.PreviousX) || player.VelocityX != 0f)
        {
            player.ReleaseGlide(1);
            return;
        }

        UpdateClimbInput(player, game);

        float radiusX = player.Facing >= 0 ? player.RadiusX - 1f : -player.RadiusX;
        bool exitedClimb = player.VelocityY < 0f
            ? HandleClimbUpCollision(player, tileQuery, radiusX)
            : HandleClimbDownCollision(player, tileQuery, radiusX);

        if (exitedClimb) return;

        if (player.InputPressActionAny())
        {
            JumpOffWall(player, game);
            return;
        }

        if (player.VelocityY != 0f)
            player.Animator?.RestoreFrame(player.ClimbValue / StepsPerClimbFrame);
    }

    private static void UpdateClimbInput(PlayerNode player, Game game)
    {
        int maxAnimationValue = player.ImageNumber * StepsPerClimbFrame;

        if (player.InputDown.IsDown(InputAction.Up))
        {
            if (game.AdvanceBaseStep && ++player.ClimbValue > maxAnimationValue)
                player.ClimbValue = 0;

            player.VelocityY = -player.ClimbAcceleration;
        }
        else if (player.InputDown.IsDown(InputAction.Down))
        {
            if (game.AdvanceBaseStep && --player.ClimbValue < 0)
                player.ClimbValue = maxAnimationValue;

            player.VelocityY = player.ClimbAcceleration;
        }
        else
        {
            player.VelocityY = 0f;
        }
    }

    private static bool HandleClimbUpCollision(PlayerNode player, TileQuery tileQuery, float radiusX)
    {
        float wallDistance = tileQuery.CheckHorizontal(
            player.Position.X + radiusX, player.Position.Y - player.RadiusY - 1f,
            player.Facing, player.SecondaryLayer);

        if (wallDistance >= LedgeMaxWallDistance)
        {
            StartLedgeClimb(player);
            return true;
        }

        if (wallDistance != 0f)
            player.VelocityY = 0f;

        float ceilingDistance = tileQuery.CheckVertical(
            player.Position.X + radiusX, player.Position.Y - player.RadiusYNormal + 1f,
            -1, player.SecondaryLayer);

        if (ceilingDistance >= 0f) return false;

        Vector2 position = player.Position;
        position.Y -= ceilingDistance;
        player.Position = position;
        player.VelocityY = 0f;
        return false;
    }

    private static void StartLedgeClimb(PlayerNode player)
    {
        player.Animation = PlayerAnimation.ClimbLedge;
        player.ClimbState = ClimbState.Ledge;
        player.VelocityY = 0f;
        player.Gravity = 0f;
        OffsetPosition(player, LedgeWallNudgeX, LedgeWallNudgeY);
    }

    private static bool HandleClimbDownCollision(PlayerNode player, TileQuery tileQuery, float radiusX)
    {
        float wallDistance = tileQuery.CheckHorizontal(
            player.Position.X + radiusX, player.Position.Y + player.RadiusY,
            player.Facing, player.SecondaryLayer);

        if (wallDistance != 0f)
        {
            player.ReleaseGlide(1);
            return true;
        }

        TileCheckResult floorData = tileQuery.CheckVerticalExtended(
            player.Position.X + radiusX, player.Position.Y + player.RadiusYNormal - 1f,
            1, player.SecondaryLayer);

        if (floorData.Distance < 0f)
        {
            HandleClimbFloorLanding(player, floorData.Distance, floorData.Angle);
            return true;
        }

        return false;
    }

    private static void HandleClimbFloorLanding(PlayerNode player, float floorDistance, float floorAngle)
    {
        player.Land();
        player.VelocityY = 0f;
        player.Animation = PlayerAnimation.Idle;
        player.Angle = floorAngle;

        Vector2 position = player.Position;
        position.Y += floorDistance + player.RadiusY;
        player.Position = position;
    }

    private static void JumpOffWall(PlayerNode player, Game game)
    {
        player.Animation = PlayerAnimation.Spin;
        player.Action = PlayerAction.None;
        player.IsJumping = true;
        player.Facing *= -1;
        player.VelocityX = JumpVelocityX * player.Facing;
        player.VelocityY = player.JumpMinVelocity;
        player.RadiusX = player.RadiusXSpin;
        player.RadiusY = player.RadiusYSpin;
        player.ResetGravity();

        game.Audio?.PlaySfx(player.Sounds.Jump);
    }

    private static void UpdateLedge(PlayerNode player, Game game)
    {
        if (!game.AdvanceBaseStep) return;

        Animator? animator = player.Animator;
        if (animator is null) return;

        if (animator.Timer == animator.Duration)
        {
            switch (animator.Frame)
            {
                case 1: OffsetPosition(player, LedgeMoveXFrame1, LedgeMoveYFrame1); break;
                case 2: OffsetPosition(player, LedgeMoveXFrame2, LedgeMoveYFrame2); break;
            }
        }
        else if (animator.Timer < 0)
        {
            player.Land();
            player.Animation = PlayerAnimation.Idle;
            OffsetPosition(player, LedgeDropX, LedgeDropY);
        }
    }

    private static void OffsetPosition(PlayerNode player, float offsetX, float offsetY)
    {
        Vector2 position = player.Position;
        position.X += offsetX * player.Facing;
        position.Y += offsetY;
        player.Position = position;
    }
}
