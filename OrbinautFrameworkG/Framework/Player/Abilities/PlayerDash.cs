using Framework.Input;
using Framework.Player.Enums;

namespace Framework.Player.Abilities;

public static class PlayerDash
{
    private const float IncrementValue = 0.390625f;
    private const float MinSpeed = IncrementValue * 30f;
    private const float CameraDelayBase = 32f;
    private const float CameraDelayFactor = 2f;
    private const float SuperSpeedCapMultiplier = 1.5f;
    private const float DefaultSpeedCapMultiplier = 2f;

    public static bool Update(PlayerNode player)
    {
        Game game = Game.Current;
        if (!game.Rules.Dash || player.PlayerType != PlayerCharacter.Sonic ||
            player is { IsCpu: true, CpuControlTimer: 0 }) return false;

        if (player.Action != PlayerAction.Dash)
        {
            if (player.Action != PlayerAction.None || player.Animation != PlayerAnimation.LookUp ||
                !player.InputDown.IsDown(InputAction.Up) || !player.InputPressActionAny()) return false;

            player.Animation = PlayerAnimation.Move;
            player.Action = PlayerAction.Dash;
            player.DashVelocity = 0f;

            game.Audio?.PlaySfx(player.Sounds.DashCharge);
        }

        float speedCap = player.ItemSpeedTimer > 0 || player.SuperTimer > 0
            ? player.TopSpeed * SuperSpeedCapMultiplier
            : player.TopSpeed * DefaultSpeedCapMultiplier;

        if (player.InputDown.IsDown(InputAction.Up))
        {
            player.DashVelocity = Math.Min(player.DashVelocity + IncrementValue * player.StepScale, speedCap);
            player.Speed = player.DashVelocity * player.Facing;

            return false;
        }

        if (Math.Abs(player.Speed) >= Math.Min(MinSpeed, speedCap)) return ReleaseDash(player, game);

        player.Action = PlayerAction.None;
        player.Speed = 0f;

        game.Audio?.StopSfx(player.Sounds.DashCharge);

        return false;
    }

    private static bool ReleaseDash(PlayerNode player, Game game)
    {
        player.Action = PlayerAction.None;

        float rawCameraDelay = -((Math.Abs(player.Speed) - MinSpeed) * CameraDelayFactor) + CameraDelayBase;

        game.Audio?.StopSfx(player.Sounds.DashCharge);
        game.Audio?.PlaySfx(player.Sounds.DashRelease);

        player.SetCameraDelay((int)MathF.Floor(rawCameraDelay * 0.5f));
        player.SetVelocity();

        return true;
    }
}
