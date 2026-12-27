using Framework.Player.Abilities;
using Framework.Player.Collision;
using Framework.Player.Cpu;
using Framework.Player.Debug;
using Framework.Player.Enums;
using Framework.Player.Movement;
using Framework.Utilities;

namespace Framework.Player;

/// <summary>
///     Orchestrates the per-frame update cycle and state dispatch for the player.
/// </summary>
public static class PlayerStep
{
    public static void BeginStep(PlayerNode player, Game? game = null)
    {
        player.PreviousX = player.Position.X;
        player.PreviousY = player.Position.Y;
        player.PreviousVelocityX = player.WallClampedX ? player.Speed * MathG.Cos(player.Angle) : player.VelocityX;
        player.PreviousVelocityY = player.WallClampedY ? player.Speed * -MathG.Sin(player.Angle) : player.VelocityY;
        player.WallClampedX = false;
        player.WallClampedY = false;
        game ??= Game.Current;
        player.StepScale = game.StepScale;

        player.UpdateInput();

        if (player.StepDisabled) return;

        switch (player.State)
        {
            case PlayerState.Default:
                if (PlayerDebugMode.Enter(player))
                    break;

                player.UpdateParameters();
                if (player.IsCpu)
                    PlayerCpu.Update(player, game);

                if (player.State == PlayerState.Default)
                {
                    if (player.IsGrounded)
                        UpdateGrounded(player);
                    else
                        UpdateAirborne(player);

                    PlayerCarry.Update(player);
                }

                PlayerWater.Update(player);
                PlayerStatus.Update(player);

                player.UpdateAnimation();
                player.UpdateHitbox(game);
                player.RecordStepData();

                break;

            case PlayerState.Manual:
            case PlayerState.ManualNoInteract:
                if (PlayerDebugMode.Enter(player))
                    break;

                if (player.IsCpu)
                    PlayerCpu.Update(player, game);

                PlayerWater.Update(player);
                PlayerStatus.Update(player);

                player.UpdateAnimation();
                player.UpdateHitbox(game);
                player.RecordStepData();

                break;

            case PlayerState.Hurt:
                if (PlayerDebugMode.Enter(player))
                    break;

                player.PlayerLevelBound();
                player.UpdatePosition();
                PlayerCollisionAirRegular.Update(player);
                player.UpdateAnimation();
                player.UpdateHitbox(game);
                player.RecordStepData();

                break;

            case PlayerState.Death:
                if (PlayerDebugMode.Enter(player))
                    break;

                PlayerDeath.Update(player);
                player.UpdatePosition();
                player.UpdateAnimation();
                player.UpdateHitbox(game);
                player.RecordStepData();

                break;

            case PlayerState.DebugMode:
                PlayerDebugMode.Update(player);

                break;

            case PlayerState.Respawn:
                if (player.ViewDataReference is { VelocityX: 0f, VelocityY: 0f })
                    player.State = PlayerState.Default;

                break;
        }

        PlayerPalette.Update(player);
        player.InteractFlag = true;
    }

    private static void UpdateGrounded(PlayerNode player)
    {
        if (PlayerSpinDash.Update(player) || PlayerDash.Update(player) || PlayerJumpStart.Update(player)) return;
        PlayerHammer.UpdateDash(player);

        if (player.Animation == PlayerAnimation.Spin)
        {
            PlayerSlopePhysics.UpdateResistRoll(player);
            PlayerMovementGroundRoll.Update(player);
        }
        else
        {
            PlayerSlopePhysics.UpdateResist(player);
            PlayerMovementGroundRegular.Update(player);
            PlayerBalance.Update(player);
        }

        PlayerCollisionGroundWalls.Update(player);
        player.RollStart();

        if (player.PlayerLevelBound()) return;
        player.UpdatePosition();
        PlayerCollisionGroundFloor.Update(player);
        PlayerSlopePhysics.UpdateRepel(player);
    }

    private static void UpdateAirborne(PlayerNode player)
    {
        if (PlayerJump.Update(player)) return;

        PlayerDropDash.Update(player);
        PlayerFlight.Update(player);
        PlayerClimb.Update(player);
        PlayerGlide.Update(player);
        PlayerHammer.UpdateSpin(player);
        PlayerHammer.UpdateDash(player);

        PlayerMovementAir.Update(player);

        if (player.PlayerLevelBound()) return;
        player.UpdatePosition();

        if (player.Action == PlayerAction.Glide)
            PlayerCollisionAirGlide.Update(player);
        else if (player.Action != PlayerAction.Climb)
            PlayerCollisionAirRegular.Update(player);
    }
}
