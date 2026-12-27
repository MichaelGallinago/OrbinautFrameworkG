using Framework.Animations;
using Framework.Input;
using Framework.Player.Enums;
using Framework.Utilities;

namespace Framework.Player.Movement;

public static class PlayerMovementGroundRegular
{
    public static void Update(PlayerNode player)
    {
        PlayerAction action = player.Action;
        if (action is PlayerAction.SpinDash or PlayerAction.Dash or PlayerAction.HammerDash) return;

        PlayerAnimation animation = player.Animation;
        if (animation is PlayerAnimation.GlideGround or PlayerAnimation.GlideLand &&
            (player.InputDown.IsDown(InputAction.Down) || player.Speed != 0f))
            player.GroundLockTimer = 0;

        if (player.GroundLockTimer == 0)
        {
            Game game = Game.Current;
            var isBraking = false;

            if (player.InputDown.IsDown(InputAction.Left))
                ApplyDirectionalInput(player, game, -1, ref isBraking);

            if (player.InputDown.IsDown(InputAction.Right))
                ApplyDirectionalInput(player, game, 1, ref isBraking);

            Animator? animator = player.Animator;
            if (player.SetPushAnimationBy is not null && player.Animation == PlayerAnimation.Move &&
                animator is not null && animator.Timer == animator.Duration)
                player.Animation = PlayerAnimation.Push;

            var angleQuadrant = Quadrant.FromAngle(player.Angle);
            bool runningFast = Math.Abs(player.Speed) >= PlayerNode.ParameterSkidSpeedThreshold;

            UpdateGroundAnimation(player, game, animator, isBraking, runningFast, angleQuadrant);
        }

        ApplyGroundFriction(player);
        player.SetVelocity();
    }

    private static void UpdateGroundAnimation(
        PlayerNode player, Game game, Animator? animator, bool isBraking, bool runningFast, Quadrant angleQuadrant)
    {
        if (angleQuadrant == Quadrant.Down && player.Speed == 0f)
            UpdateStationaryAnimation(player);
        else if (player.Animation != PlayerAnimation.Skid)
            UpdateMovingOrSkidAnimation(player, game, animator, isBraking, runningFast, angleQuadrant);
        else if (animator is not null && animator.Timer < 0 && isBraking && runningFast) animator.Timer = 1;
    }

    private static void UpdateStationaryAnimation(PlayerNode player)
    {
        if (player.InputDown.IsDown(InputAction.Up))
            player.Animation = PlayerAnimation.LookUp;
        else if (player.InputDown.IsDown(InputAction.Down))
            player.Animation = PlayerAnimation.Duck;
        else if (player.Animation != PlayerAnimation.Wait)
            player.Animation = PlayerAnimation.Idle;

        player.SetPushAnimationBy = null;
    }

    private static void UpdateMovingOrSkidAnimation(
        PlayerNode player, Game game, Animator? animator, bool isBraking, bool runningFast, Quadrant angleQuadrant)
    {
        if (isBraking && runningFast && angleQuadrant == Quadrant.Down &&
            animator is not null && animator.Timer > 0)
        {
            player.Animation = PlayerAnimation.Skid;
            player.SkidTimer = 0;

            game.Audio?.PlaySfx(player.Sounds.Skid);
        }
        else if (player.Animation is not (PlayerAnimation.Push or PlayerAnimation.Flip))
        {
            player.Animation = PlayerAnimation.Move;
        }
    }

    private static void ApplyDirectionalInput(PlayerNode player, Game game, int direction, ref bool isBraking)
    {
        if (player.Speed * direction < 0f)
        {
            player.Speed += direction * player.Deceleration * player.StepScale;
            bool crossedZero = direction < 0 ? player.Speed < 0f : player.Speed >= 0f;
            if (crossedZero)
                player.Speed = direction * 0.5f;
            isBraking = true;
            return;
        }

        if (game.Rules.SpeedCap || player.Speed * direction < player.TopSpeed)
        {
            float nextSpeed = player.Speed + direction * player.Acceleration * player.StepScale;
            player.Speed = direction < 0
                ? Math.Max(nextSpeed, -player.TopSpeed)
                : Math.Min(nextSpeed, player.TopSpeed);
        }

        if (player.Facing != direction)
        {
            player.Facing = direction;
            player.Animation = PlayerAnimation.Move;
            player.SetPushAnimationBy = null;
            player.Animator?.Restart();
        }

        if (player.Animation == PlayerAnimation.Skid)
            player.Animation = PlayerAnimation.Move;
    }

    private static void ApplyGroundFriction(PlayerNode player)
    {
        if (!player.InputDown.IsDown(InputAction.Left) && !player.InputDown.IsDown(InputAction.Right))
            player.Speed = MathG.MoveToward(player.Speed, 0f, player.Friction * player.StepScale);
    }
}
