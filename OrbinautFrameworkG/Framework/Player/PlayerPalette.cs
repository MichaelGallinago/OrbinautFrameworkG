using Framework.Palette;
using Framework.Player.Enums;

namespace Framework.Player;

public static class PlayerPalette
{
    private const int SuperBaseColourLimit = 2;
    private const int DefaultColourIndex = 1;
    private const int SonicNormalFadeLastColour = 21;
    private const int SonicNormalFadeDuration = 4;

    private static readonly PaletteProfile SonicProfile =
        new(7, 19, 4, 8, 16, 7);

    private static readonly PaletteProfile TailsProfile =
        new(2, 28, 12, 12, 7, 2);

    private static readonly PaletteProfile KnucklesProfile =
        new(3, 17, 15, 3, 11, 3);

    private static readonly PaletteProfile AmyProfile =
        new(13, 25, 7, 12, 13, 2);

    public static void Update(PlayerNode player)
    {
        Game game = Game.Current;

        PaletteSystem palette = game.Palette;
        int[] slots = player.PaletteSlots;
        if (slots.Length == 0) return;

        int colour = palette.GetIndex(PaletteSystem.MapPlayer, slots[0]);
        var colourLast = 0;
        var colourLoop = 0;
        var duration = 0;

        PaletteProfile? profile = GetProfile(player.PlayerType);
        if (profile.HasValue)
        {
            duration = colour < SuperBaseColourLimit
                ? profile.Value.Stage1Duration
                : colour < profile.Value.MidColourLimit
                    ? profile.Value.Stage2Duration
                    : profile.Value.Stage3Duration;
            colourLast = profile.Value.LastColour;
            colourLoop = profile.Value.LoopColour;
        }

        if (player.SuperTimer <= 0)
        {
            if (colour > DefaultColourIndex)
            {
                if (player.PlayerType == PlayerCharacter.Sonic)
                {
                    colourLast = SonicNormalFadeLastColour;
                    duration = SonicNormalFadeDuration;
                }
            }
            else
            {
                colourLast = DefaultColourIndex;
                duration = 0;
            }

            colourLoop = DefaultColourIndex;
        }

        if (player.LastPaletteDuration == duration
            && player.LastPaletteLoop == colourLoop
            && player.LastPaletteLast == colourLast
            && player.LastPaletteColour == colour)
            return;

        player.LastPaletteDuration = duration;
        player.LastPaletteLoop = colourLoop;
        player.LastPaletteLast = colourLast;
        player.LastPaletteColour = colour;

        palette.SetRotation(PaletteSystem.MapPlayer, slots, duration, colourLoop, colourLast);
    }

    private static PaletteProfile? GetProfile(PlayerCharacter character) => character switch
    {
        PlayerCharacter.Sonic => SonicProfile,
        PlayerCharacter.Tails => TailsProfile,
        PlayerCharacter.Knuckles => KnucklesProfile,
        PlayerCharacter.Amy => AmyProfile,
        _ => null
    };

    private readonly record struct PaletteProfile(
        int MidColourLimit,
        int Stage1Duration,
        int Stage2Duration,
        int Stage3Duration,
        int LastColour,
        int LoopColour);
}
