using Framework.Input;
using Framework.Player.Effects;
using Framework.Player.Enums;
using Framework.Rooms;
using Godot;

namespace Framework.Player.Abilities;

public static class PlayerSpinDash
{
    private const float MinSpeed = 8f;
    private const float SuperSpeed = 11f;
    private const float SpeedPerCharge = 0.5f;
    private const float ChargeDecayStep = 0.125f;
    private const float ChargeDecayDivisor = 256f;
    private const float ChargeMax = 8f;
    private const float ChargePerPress = 2f;
    private const float PitchPerPress = 0.1f;
    private const float PitchMax = 1.5f;
    private const float PitchBase = 1f;
    private const float CameraDelayBase = 32f;
    private const float CameraDelayFactor = 2f;

    public static bool Update(PlayerNode player)
    {
        Game game = Game.Current;
        if (!game.Rules.SpinDash) return false;

        if (player.Action != PlayerAction.SpinDash)
        {
            TryStartSpinDash(player, game);
            return false;
        }

        if (player.InputDown.IsDown(InputAction.Down))
        {
            UpdateCharge(player, game);
            return false;
        }

        float speed = (player.SuperTimer > 0 ? SuperSpeed : MinSpeed) +
                      MathF.Round(player.SpinDashCharge, MidpointRounding.ToEven) * SpeedPerCharge;
        float rawCameraDelay = -((speed - MinSpeed) * CameraDelayFactor) + CameraDelayBase;

        return ReleaseSpinDash(player, game, speed, rawCameraDelay);
    }

    private static void TryStartSpinDash(PlayerNode player, Game game)
    {
        if (player.Action != PlayerAction.None ||
            (player.Animation != PlayerAnimation.Duck && player.Animation != PlayerAnimation.GlideLand) ||
            !player.InputDown.IsDown(InputAction.Down) || !player.InputPressActionAny()) return;

        player.Animation = PlayerAnimation.SpinDash;
        player.Action = PlayerAction.SpinDash;
        player.SpinDashCharge = 0f;
        player.SpinDashPitch = PitchBase;
        player.VelocityX = 0f;
        player.VelocityY = 0f;

        SpinDashDust dust =
            Room.Current.SpawnObject<SpinDashDust>(player.SpinDashDustPrefab, player.Position.X,
                player.Position.Y + player.RadiusY);
        dust.Player = player;

        game.Audio?.PlaySfx(player.Sounds.SpinCharge);
    }

    private static void UpdateCharge(PlayerNode player, Game game)
    {
        if (game.AdvanceBaseStep && player.SpinDashCharge > 0f)
            player.SpinDashCharge -= MathF.Floor(player.SpinDashCharge / ChargeDecayStep) / ChargeDecayDivisor;

        if (!player.InputPressActionAny()) return;

        player.Animator?.Restart();
        player.SpinDashCharge = Math.Min(player.SpinDashCharge + ChargePerPress, ChargeMax);

        bool chargePlaying = game.Audio?.IsSfxPlaying(player.Sounds.SpinCharge) == true;
        player.SpinDashPitch = player.SpinDashCharge > 0f && chargePlaying
            ? Math.Min(player.SpinDashPitch + PitchPerPress, PitchMax)
            : PitchBase;

        game.Audio?.PlaySfx(player.Sounds.SpinCharge, player.SpinDashPitch);
    }

    private static bool ReleaseSpinDash(PlayerNode player, Game game, float speed, float rawCameraDelay)
    {
        Vector2 position = player.Position;
        position.Y += player.RadiusY - player.RadiusYSpin;
        player.Position = position;
        player.RadiusX = player.RadiusXSpin;
        player.RadiusY = player.RadiusYSpin;
        player.Animation = PlayerAnimation.Spin;
        player.Action = PlayerAction.None;
        player.Speed = speed * player.Facing;

        player.SetCameraDelay((int)MathF.Floor(rawCameraDelay * 0.5f));
        player.SetVelocity();

        game.Audio?.StopSfx(player.Sounds.SpinCharge);
        game.Audio?.PlaySfx(player.Sounds.SpinRelease);

        return true;
    }
}
