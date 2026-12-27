namespace Framework.Player;

/// <summary>
///     Tracks enemy hit combo chains and calculates score awards.
/// </summary>
public sealed class PlayerScore
{
    private const int ComboLowThreshold = 4;
    private const int ComboHighThreshold = 16;
    private const int ComboMidIndex = 4;
    private const int ComboMaxIndex = 5;

    public int Combo { get; set; }
    public static int[] Values { get; } = [10, 100, 200, 500, 1000, 10000];

    public void Reset() => Combo = 0;

    public static void AddScore(int scoreCombo)
    {
        Game game = Game.Current;

        int index = scoreCombo < ComboLowThreshold
            ? scoreCombo
            : scoreCombo < ComboHighThreshold
                ? ComboMidIndex
                : ComboMaxIndex;
        game.Session.ScoreCount += Values[index];
    }
}
