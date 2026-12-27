using Framework.Collision;
using Framework.Player.Enums;
using Framework.Utilities;
using Godot;

namespace Framework.Player.Abilities;

public static class PlayerJumpStart
{
    private const float CeilingMaxDistance = 6f;

    public static bool Update(PlayerNode player)
    {
        PlayerAction action = player.Action;
        if (action is PlayerAction.SpinDash or PlayerAction.Dash || player.IsForcedRoll) return false;

        if (!player.InputPressActionAny()) return false;

        Game game = Game.Current;
        TileQuery? tileQuery = player.TileQuery;
        if (tileQuery is null) return false;

        var angleQuadrant = Quadrant.FromAngle(player.Angle);
        Vector2 position = player.Position;
        float ceilingDistance = CeilingMaxDistance;

        switch (angleQuadrant)
        {
            case Quadrant.Down:
                ceilingDistance = tileQuery.CheckTwoVertical(
                    position.X - player.RadiusX, position.Y - player.RadiusY,
                    position.X + player.RadiusX - 1f, position.Y - player.RadiusY,
                    -1, player.SecondaryLayer, angleQuadrant);
                break;

            case Quadrant.Right:
                ceilingDistance = tileQuery.CheckTwoHorizontal(
                    position.X - player.RadiusY, position.Y - player.RadiusX,
                    position.X - player.RadiusY, position.Y + player.RadiusX - 1f,
                    -1, player.SecondaryLayer, angleQuadrant);
                break;

            case Quadrant.Left:
                ceilingDistance = tileQuery.CheckTwoHorizontal(
                    position.X + player.RadiusY - 1f, position.Y - player.RadiusX,
                    position.X + player.RadiusY - 1f, position.Y + player.RadiusX - 1f,
                    1, player.SecondaryLayer, angleQuadrant);
                break;
        }

        if (ceilingDistance < CeilingMaxDistance) return false;

        if (player.Animation != PlayerAnimation.Spin)
        {
            position.Y += player.RadiusY - player.RadiusYSpin;
            player.Position = position;
            player.RadiusX = player.RadiusXSpin;
            player.RadiusY = player.RadiusYSpin;
        }
        else if (game.Rules.RollLock && game.Rules.PlayerPhysics != PhysicsSet.CD)
        {
            player.AirLockFlag = true;
        }

        player.VelocityX += player.JumpVelocity * MathG.Sin(player.Angle);
        player.VelocityY += player.JumpVelocity * MathG.Cos(player.Angle);

        player.IsJumping = true;
        player.IsGrounded = false;
        player.OnObject = null;
        player.SetPushAnimationBy = null;
        player.StickToConvex = false;
        player.Animation = PlayerAnimation.Spin;

        game.Audio?.PlaySfx(player.Sounds.Jump);

        return true;
    }
}
