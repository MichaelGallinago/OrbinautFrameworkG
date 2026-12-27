using Framework.Camera;
using Framework.Player.Effects;
using Framework.Player.Enums;
using Framework.Rooms;
using Godot;

namespace Framework.Player.Abilities;

public static class PlayerDropDash
{
    private const int ForceNormal = 8;
    private const int ForceSuper = 12;
    private const int MaxSpeedNormal = 12;
    private const int MaxSpeedSuper = 13;
    private const int SuperShakeTimer = 6;
    private const int RetainSpeedShift = 2;
    private const int SlopeReverseSpeedShift = 1;
    private const int ReleaseCameraDelay = 8;

    public static void Update(PlayerNode player)
    {
        Game game = Game.Current;
        if (!game.Rules.DropDash || player.Action != PlayerAction.DropDash) return;

        if (player is { IsGrounded: true, DropDashCharge: >= PlayerNode.ParameterDropDashCharge })
        {
            ReleaseDropDash(player, game);
            return;
        }

        if (game.Session.GetPlayerShield(player.PlayerIndex) > ShieldType.Normal &&
            player is { SuperTimer: <= 0, ItemInvincibilityTimer: 0 })
        {
            player.Action = PlayerAction.None;
            return;
        }

        UpdateAirCharge(player, game);
    }

    public static void UpdateAirCharge(PlayerNode player, Game game)
    {
        if (player.InputDownActionAny())
        {
            if (game.AdvanceBaseStep && player.DropDashCharge >= 0 &&
                ++player.DropDashCharge == PlayerNode.ParameterDropDashCharge)
                game.Audio?.PlaySfx(player.Sounds.DropDash);

            player.AirLockFlag = false;
        }
        else if (player.DropDashCharge > 0)
        {
            player.DropDashCharge = player.DropDashCharge >= PlayerNode.ParameterDropDashCharge ? -1 : 0;
        }
    }

    private static void ReleaseDropDash(PlayerNode player, Game game)
    {
        Vector2 position = player.Position;
        position.Y += player.RadiusY - player.RadiusYSpin;
        player.Position = position;
        player.RadiusX = player.RadiusXSpin;
        player.RadiusY = player.RadiusYSpin;

        int force = ForceNormal;
        int maxSpeed = MaxSpeedNormal;

        if (player.SuperTimer > 0)
        {
            force = ForceSuper;
            maxSpeed = MaxSpeedSuper;

            ViewData? viewData = player.ViewDataReference;
            if (viewData is { Target: null } && viewData.Index == player.PlayerIndex)
                viewData.ShakeTimer = SuperShakeTimer;
        }

        int direction = player.Facing == -1 ? -1 : 1;
        if (player.VelocityX * direction >= 0f)
        {
            float updatedSpeed = ((int)player.Speed >> RetainSpeedShift) + force * direction;
            player.Speed = direction < 0
                ? MathF.Max(updatedSpeed, -maxSpeed)
                : MathF.Min(updatedSpeed, maxSpeed);
        }
        else if (player.Angle != 0f)
        {
            player.Speed = ((int)player.Speed >> SlopeReverseSpeedShift) + force * direction;
        }
        else
        {
            player.Speed = force * direction;
        }

        player.Animation = PlayerAnimation.Spin;
        player.SetCameraDelay(ReleaseCameraDelay);

        DropDashDust dust =
            Room.Current.SpawnObject<DropDashDust>(player.DropDashDustPrefab, player.Position.X,
                player.Position.Y + player.RadiusY);
        dust.Scale = new Vector2(player.Facing, 1f);

        game.Audio?.StopSfx(player.Sounds.DropDash);
        game.Audio?.PlaySfx(player.Sounds.SpinRelease);
    }
}
