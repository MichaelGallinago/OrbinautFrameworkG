namespace Framework.Utilities;

/// <summary>
///     Deterministic pseudo-random number generator for gameplay logic.
/// </summary>
public static class GameRandom
{
    private const int DefaultSeed = 4444;

    private static Random _random = new(DefaultSeed);

    /// <summary>
    ///     Sets the seed for deterministic random generation.
    /// </summary>
    public static void SetSeed(int seed) => _random = new Random(seed);

    /// <summary>
    ///     Returns a non-negative random integer up to maxInclusive.
    /// </summary>
    public static int Next(int maxInclusive) => _random.Next(0, maxInclusive + 1);

    /// <summary>
    ///     Returns a random integer within [minInclusive, maxInclusive].
    /// </summary>
    public static int Range(int minInclusive, int maxInclusive) => _random.Next(minInclusive, maxInclusive + 1);

    /// <summary>
    ///     Returns either -1 or 1 randomly.
    /// </summary>
    public static int Sign() => _random.Next(0, 2) == 0 ? -1 : 1;

    /// <summary>
    ///     Returns a random float in [0.0, 1.0).
    /// </summary>
    public static float NextSingle() => _random.NextSingle();
}
