using Framework.Player.Enums;

namespace Framework.Save;

public record struct SaveData
{
    public const int GameProgressMax = 255;
    public const int Size = 10;
    private const int ScoreBase = 100;
    private const int ScoreDigitPairs = 4;
    private const int ScoreOffset = 6;
    public int ContinueCount;
    public int EmeraldCount;

    public int GameProgressFlag;
    public int LifeCount;
    public int PlayerCpu;
    public int PlayerMain;
    public int ScoreCount;

    /// <summary>
    ///     Serialises this save slot into the 10-byte binary format at <paramref name="destination" />.
    /// </summary>
    public readonly void WriteTo(Span<byte> destination)
    {
        destination[0] = (byte)GameProgressFlag;
        destination[1] = (byte)PlayerMain;
        destination[2] = (byte)PlayerCpu;
        destination[3] = (byte)EmeraldCount;
        destination[4] = (byte)ContinueCount;
        destination[5] = (byte)LifeCount;
        destination[ScoreOffset] = (byte)(ScoreCount % ScoreBase);
        destination[ScoreOffset + 1] = (byte)(FloorDivide(ScoreCount, ScoreBase) % ScoreBase);
        destination[ScoreOffset + 2] = (byte)(FloorDivide(ScoreCount, ScoreBase * ScoreBase) % ScoreBase);
        destination[ScoreOffset + 3] = (byte)(FloorDivide(ScoreCount, ScoreBase * ScoreBase * ScoreBase) % ScoreBase);
    }

    /// <summary>
    ///     Deserialises a 10-byte binary save slot from <paramref name="source" />.
    /// </summary>
    public static bool TryReadFrom(ReadOnlySpan<byte> source, out SaveData data)
    {
        data = default;
        if (source.Length < Size) return false;

        data.GameProgressFlag = source[0];
        data.PlayerMain = source[1];
        data.PlayerCpu = source[2];
        data.EmeraldCount = source[3];
        data.ContinueCount = source[4];
        data.LifeCount = source[5];

        var score = 0;
        var place = 1;
        for (var digit = 0; digit < ScoreDigitPairs; digit++)
        {
            score += source[ScoreOffset + digit] * place;
            place *= ScoreBase;
        }

        data.ScoreCount = score;
        return true;
    }

    public static SaveData FromSession(GameSessionState session) => new()
    {
        GameProgressFlag = session.GameProgressFlag,
        PlayerMain = (int)session.PlayerMain,
        PlayerCpu = (int)session.PlayerCpu,
        EmeraldCount = session.EmeraldCount,
        ContinueCount = session.ContinueCount,
        LifeCount = session.LifeCount,
        ScoreCount = session.ScoreCount
    };

    public readonly void ApplyTo(GameSessionState session)
    {
        session.GameProgressFlag = GameProgressFlag;
        session.PlayerMain = (PlayerCharacter)PlayerMain;
        session.PlayerCpu = (PlayerCharacter)PlayerCpu;
        session.EmeraldCount = EmeraldCount;
        session.ContinueCount = ContinueCount;
        session.LifeCount = LifeCount;
        session.ScoreCount = ScoreCount;
    }

    private static int FloorDivide(int value, int positiveDivisor)
    {
        int quotient = value / positiveDivisor;
        return value < 0 && value % positiveDivisor != 0 ? quotient - 1 : quotient;
    }
}
