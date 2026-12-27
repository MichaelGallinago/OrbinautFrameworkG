using Framework.Player.Enums;
using Godot;

namespace Framework.Player.Abilities;

public static class PlayerFlight
{
    private const float AscendMinVelocityY = -1f;
    private const int AscendMaxTimer = 31;
    private const int TailsSoundOffset = 8;
    private const int TailsSoundPeriod = 16;

    public static void Update(PlayerNode player)
    {
        if (player.Action != PlayerAction.Flight) return;

        bool advance = Game.Current.AdvanceBaseStep;
        if (advance && player.FlightTimer > 0)
            player.FlightTimer--;

        if (player.AscendTimer > 0)
        {
            if (player.VelocityY >= AscendMinVelocityY)
            {
                player.Gravity = PlayerNode.ParameterGravityTailsUp;

                if (advance && ++player.AscendTimer == AscendMaxTimer)
                    player.AscendTimer = 0;
            }
            else
            {
                player.AscendTimer = 0;
            }
        }
        else
        {
            if (player.FlightTimer > 0 &&
                (!player.IsUnderwater || player.CarryTarget is null) &&
                player.InputPressActionAny())
                player.AscendTimer = 1;

            player.Gravity = PlayerNode.ParameterGravityTailsDown;
        }

        PlayTailsSound(player);

        player.Animation = player.IsUnderwater
            ? player.FlightTimer > 0 ? PlayerAnimation.Swim : PlayerAnimation.SwimTired
            : player.FlightTimer > 0
                ? PlayerAnimation.Fly
                : PlayerAnimation.FlyTired;
    }

    public static void PlayTailsSound(PlayerNode player)
    {
        Game game = Game.Current;

        if (!game.AdvanceBaseStep ||
            (game.FrameCounter + TailsSoundOffset) % TailsSoundPeriod != 0 ||
            player.IsUnderwater ||
            !player.IsDrawn())
            return;

        if (player.CpuState != CpuState.Respawn)
        {
            AudioStream stream = player.FlightTimer > 0 ? player.Sounds.Flight : player.Sounds.Flight2;
            game.Audio?.PlaySfx(stream);
        }
        else if (game.Rules.CpuBehaviour == CpuBehaviour.S3)
        {
            game.Audio?.PlaySfx(player.Sounds.Flight);
        }
    }
}
