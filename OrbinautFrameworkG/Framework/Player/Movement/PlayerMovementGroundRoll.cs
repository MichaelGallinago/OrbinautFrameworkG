using Framework.Input;
using Framework.Player.Enums;
using Framework.Utilities;
using Godot;

namespace Framework.Player.Movement;

public static class PlayerMovementGroundRoll
{
    private const float ForcedRollCdMinSpeed = 2f;
    private const float ForcedRollS1Speed = 2f;
    private const float ForcedRollDefaultSpeed = 4f;
    private const float RollMaxVelocityX = 16f;

    public static void Update(PlayerNode player)
    {
        Game game = Game.Current;
        PhysicsSet physics = game.Rules.PlayerPhysics;

        if (player.GroundLockTimer == 0)
        {
            if (player.InputDown.IsDown(InputAction.Left))
            {
                if (player.Speed > 0f)
                {
                    player.Speed -= player.RollDeceleration * player.StepScale;
                    if (player.Speed < 0f)
                        player.Speed = -0.5f;
                }
                else
                {
                    player.Facing = -1;
                    player.SetPushAnimationBy = null;
                }
            }

            if (player.InputDown.IsDown(InputAction.Right))
            {
                if (player.Speed < 0f)
                {
                    player.Speed += player.RollDeceleration * player.StepScale;
                    if (player.Speed >= 0f)
                        player.Speed = 0.5f;
                }
                else
                {
                    player.Facing = 1;
                    player.SetPushAnimationBy = null;
                }
            }
        }

        player.Speed = MathG.MoveToward(player.Speed, 0f, player.RollFriction * player.StepScale);

        if (!player.IsForcedRoll)
        {
            if (player.Speed == 0f || (physics == PhysicsSet.SK && Math.Abs(player.Speed) < 0.5f))
            {
                player.Position = new Vector2(player.Position.X,
                    player.Position.Y + player.RadiusY - player.RadiusYNormal);
                player.RadiusX = player.RadiusXNormal;
                player.RadiusY = player.RadiusYNormal;
                player.Animation = PlayerAnimation.Idle;
            }
        }
        else
        {
            if (physics == PhysicsSet.CD)
            {
                if (player.Speed is >= 0f and < ForcedRollCdMinSpeed)
                    player.Speed = ForcedRollCdMinSpeed;
            }
            else if (player.Speed == 0f)
            {
                player.Speed = physics == PhysicsSet.S1 ? ForcedRollS1Speed : ForcedRollDefaultSpeed * player.Facing;
            }
        }

        player.SetVelocity();

        if (game.Rules.RollSpeedCap)
            player.VelocityX = Math.Clamp(player.VelocityX, -RollMaxVelocityX, RollMaxVelocityX);
    }
}
