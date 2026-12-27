using Framework.Camera;
using Framework.Input;
using Framework.Player.Enums;
using Framework.Utilities;

namespace Framework.Player.Abilities;

/// <summary>
///     Handles Amy's air hammer spin charge and grounded hammer dash.
/// </summary>
public static class PlayerHammer
{
    private const int SuperShakeTimer = 6;
    private const int DashTimerMax = 60;

    public static void UpdateSpin(PlayerNode player)
    {
        if (player.Action != PlayerAction.HammerSpin) return;

        Game game = Game.Current;

        if (player is { IsGrounded: true, DropDashCharge: >= PlayerNode.ParameterDropDashCharge })
        {
            player.Animation = PlayerAnimation.HammerDash;
            player.Action = PlayerAction.HammerDash;
            player.HammerDashTimer = 0;

            ViewData? viewData = player.ViewDataReference;
            if (player.SuperTimer > 0 && viewData is not null && viewData.Index == player.PlayerIndex)
                viewData.ShakeTimer = SuperShakeTimer;

            UpdateDash(player);

            game.Audio?.StopSfx(player.Sounds.DropDash);
            game.Audio?.PlaySfx(player.Sounds.SpinRelease);

            return;
        }

        PlayerDropDash.UpdateAirCharge(player, game);
    }

    public static void UpdateDash(PlayerNode player)
    {
        if (player.Action != PlayerAction.HammerDash) return;

        if (player is { Speed: 0f, HammerDashTimer: > 0 } ||
            (Game.Current.AdvanceBaseStep && ++player.HammerDashTimer == DashTimerMax) ||
            MathG.Cos(player.Angle) <= 0f ||
            player.SetPushAnimationBy is not null ||
            !player.InputDownActionAny())
        {
            player.Action = PlayerAction.None;
        }
        else
        {
            if ((player.InputPress.IsPressed(InputAction.Left) && player.Facing == 1) ||
                (player.InputPress.IsPressed(InputAction.Right) && player.Facing == -1))
                player.Facing *= -1;

            if (!player.IsGrounded) return;
            player.Speed = player.TopSpeed * player.Facing;
            player.SetVelocity();
        }
    }
}
