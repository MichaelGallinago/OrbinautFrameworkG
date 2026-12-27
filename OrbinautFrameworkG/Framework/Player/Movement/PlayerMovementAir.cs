using Framework.Input;
using Framework.Player.Enums;
using Framework.Utilities;

namespace Framework.Player.Movement;

public static class PlayerMovementAir
{
    private const float MaxFreeRiseVelocityY = -15.75f;
    private const float CdMaxFallVelocityY = 16f;
    private const float AirDragMinVelocityY = -4f;
    private const float AirDragStep = 0.125f;
    private const float AirDragDivisor = 256f;

    public static void Update(PlayerNode player)
    {
        if (player.Action is PlayerAction.Climb || player.IsTrueGlide()) return;

        if (player.Angle != 0f)
        {
            float doubleIncrement = MathG.AngleIncrement * 2f * player.StepScale;
            player.Angle += player.Angle >= MathF.PI ? doubleIncrement : -doubleIncrement;

            if (player.Angle is < 0f or >= MathF.Tau)
                player.Angle = 0f;
        }

        if (player is { IsJumping: false, IsForcedRoll: false } && player.Action != PlayerAction.SpinDash)
            player.VelocityY = Math.Max(MaxFreeRiseVelocityY, player.VelocityY);

        Game game = Game.Current;
        if (game.Rules.PlayerPhysics == PhysicsSet.CD)
            player.VelocityY = Math.Min(player.VelocityY, CdMaxFallVelocityY);

        if (player.Action == PlayerAction.HammerDash) return;

        if (!player.AirLockFlag)
        {
            if (player.InputDown.IsDown(InputAction.Left))
            {
                if (player.VelocityX > 0f)
                    player.VelocityX -= player.AirAcceleration * player.StepScale;
                else if (game.Rules.SpeedCap || player.VelocityX > -player.TopSpeed)
                    player.VelocityX = Math.Max(player.VelocityX - player.AirAcceleration * player.StepScale,
                        -player.TopSpeed);

                player.Facing = -1;
            }

            if (player.InputDown.IsDown(InputAction.Right))
            {
                if (player.VelocityX < 0f)
                    player.VelocityX += player.AirAcceleration * player.StepScale;
                else if (game.Rules.SpeedCap || player.VelocityX < player.TopSpeed)
                    player.VelocityX = Math.Min(player.VelocityX + player.AirAcceleration * player.StepScale,
                        player.TopSpeed);

                player.Facing = 1;
            }
        }

        if (player.VelocityY is < 0f and > AirDragMinVelocityY)
            player.VelocityX -= MathF.Floor(player.VelocityX / AirDragStep) / AirDragDivisor * player.StepScale;
    }
}
