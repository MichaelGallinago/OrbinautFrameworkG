using Framework.Input;
using Framework.Player.Collision;
using Framework.Player.Enums;
using Framework.Rooms;
using Godot;

namespace Framework.Player.Abilities;

public static class PlayerCarry
{
    private const int CarryMaxDistanceX = 16;
    private const int CarryMinDistanceY = 32;
    private const int CarryMaxDistanceY = 48;
    private const float CarryOffsetY = 28f;
    private const float CarriedJumpVelocityX = 2f;

    public static void Update(PlayerNode player)
    {
        if (player.PlayerType != PlayerCharacter.Tails) return;

        if (player.CarryCooldown > 0)
        {
            if (Game.Current.AdvanceBaseStep)
                player.CarryCooldown--;
            return;
        }

        if (player.CarryTarget is null)
        {
            TryGrabPlayer(player);
            return;
        }

        UpdateCarriedPlayer(player);
    }

    private static void TryGrabPlayer(PlayerNode player)
    {
        if (player.Action != PlayerAction.Flight) return;

        ReadOnlySpan<PlayerNode> players = Room.Current.Players;
        for (var i = 0; i < players.Length; i++)
        {
            if (i == player.PlayerIndex) continue;

            PlayerNode other = players[i];
            if (!CheckGrabAbility(player, other)) continue;

            StartCarry(player, other);
            break;
        }
    }

    private static bool CheckGrabAbility(PlayerNode player, PlayerNode other)
    {
        if (!other.IsAlive || other.Action != PlayerAction.None || other.State != PlayerState.Default) return false;

        int distanceX = (int)MathF.Floor(other.Position.X) - (int)MathF.Floor(player.Position.X);
        int distanceY = (int)MathF.Floor(other.Position.Y) - (int)MathF.Floor(player.Position.Y);

        return Math.Abs(distanceX) < CarryMaxDistanceX && distanceY is >= CarryMinDistanceY and < CarryMaxDistanceY;
    }

    private static void StartCarry(PlayerNode player, PlayerNode target)
    {
        player.CarryTarget = target;
        target.ResetSubstate();
        target.Animation = PlayerAnimation.Grab;
        target.State = PlayerState.Manual;

        Game.Current.Audio?.PlaySfx(player.Sounds.Grab);

        AttachToTails(player, target);
        PlayerCollisionAirRegular.Update(target);
    }

    private static void UpdateCarriedPlayer(PlayerNode player)
    {
        if (player.CarryTarget is not PlayerNode carryTarget)
        {
            player.ResetCarryFlags();
            return;
        }

        if (carryTarget.State != PlayerState.Manual)
        {
            player.ResetCarryFlags();
            return;
        }

        if (carryTarget.IsGrounded)
        {
            player.FreeCarryTarget();
            player.ResetCarryFlags();
            return;
        }

        if ((int)MathF.Floor(carryTarget.Position.X) != (int)MathF.Floor(player.CarryTargetX) ||
            (int)MathF.Floor(carryTarget.Position.Y) != (int)MathF.Floor(player.CarryTargetY))
        {
            player.FreeCarryTarget();
            player.ResetCarryFlags();
            return;
        }

        if (carryTarget.InputPressActionAny())
        {
            ReleaseWithJump(player, carryTarget);
            return;
        }

        AttachToTails(player, carryTarget);
        PlayerCollisionAirRegular.Update(carryTarget);
    }

    private static void ReleaseWithJump(PlayerNode player, PlayerNode carryTarget)
    {
        carryTarget.State = PlayerState.Default;
        carryTarget.IsJumping = true;
        carryTarget.Action = PlayerAction.None;
        carryTarget.Animation = PlayerAnimation.Spin;
        carryTarget.RadiusX = carryTarget.RadiusXSpin;
        carryTarget.RadiusY = carryTarget.RadiusYSpin;
        carryTarget.VelocityY = carryTarget.JumpMinVelocity;

        InputFrame inputDown = carryTarget.InputDown;
        if (inputDown.IsDown(InputAction.Left))
            carryTarget.VelocityX = -CarriedJumpVelocityX;
        else if (inputDown.IsDown(InputAction.Right))
            carryTarget.VelocityX = CarriedJumpVelocityX;

        player.CarryTarget = null;
        player.CarryCooldown = PlayerCarryState.ReleaseCooldown;

        Game.Current.Audio?.PlaySfx(carryTarget.Sounds.Jump);
    }

    private static void AttachToTails(PlayerNode player, PlayerNode carryTarget)
    {
        float targetX = player.Position.X;
        float targetY = player.Position.Y + CarryOffsetY;

        carryTarget.Position = new Vector2(targetX, targetY);
        carryTarget.Scale = new Vector2(player.Facing, 1f);
        carryTarget.Facing = player.Facing;
        carryTarget.VelocityX = player.VelocityX;
        carryTarget.VelocityY = player.VelocityY;

        player.CarryTargetX = targetX;
        player.CarryTargetY = targetY;
    }
}
