using System.Globalization;

namespace Framework.Rooms.LevelSelection;

/// <summary>
///     Catalogue and layout definitions for the level select screen.
/// </summary>
public static class LevelSelectCatalog
{
    public const int HexEntryCount = 256;
    public const string SoundTestEntry = "SOUND TEST";
    public const string PageBreakMarker = "/n";
    public const string PlayerMarker = "/p";
    private const char EntrySeparator = '|';

    public static readonly string[] LevelEntries =
    [
        "GREEN HILL|1",
        "		   |2",
        "		   |3",
        "",
        "EMERALD HILL|1",
        "		     |2",
        "",
        "UNDEFINED|1",
        "         |2",
        "",
        "UNDEFINED|1",
        "         |2",
        "",
        "UNDEFINED|1",
        "         |2",
        "",
        "UNDEFINED|1",
        "         |2",
        "",
        "UNDEFINED|1",
        "         |2",
        PageBreakMarker,
        "UNDEFINED|1",
        "         |2",
        PlayerMarker,
        "",
        "TRIAL STADIUM",
        "",
        "",
        "SPECIAL STAGE",
        "",
        "",
        "BONUS STAGE",
        "",
        "",
        SoundTestEntry
    ];

    public static readonly string[] EntryMainNames = CreateMainNames();
    public static readonly string?[] EntryActLabels = CreateActLabels();
    public static readonly string[] HexStrings = CreateHexStrings();
    public static readonly string[] SoundTestStrings = CreateSoundTestStrings();

    public static readonly int[] BackgroundPlaybackData =
    [
        0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
        0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
        0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
        0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
        0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
        1, 1, 1, 2, 2, 2,
        3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3,
        3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3,
        3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3,
        3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3,
        3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3,
        2, 2, 2, 1, 1, 1
    ];

    public static bool IsStringEntry(int index)
    {
        if (index < 0 || index >= LevelEntries.Length) return false;
        string entry = LevelEntries[index].Trim();
        return entry.Length > 0 && entry[0] != '/';
    }

    private static string[] CreateMainNames()
    {
        var result = new string[LevelEntries.Length];
        for (var i = 0; i < LevelEntries.Length; i++)
        {
            string raw = LevelEntries[i];
            int separatorIndex = raw.IndexOf(EntrySeparator);
            result[i] = separatorIndex >= 0 ? raw[..separatorIndex] : raw;
        }

        return result;
    }

    private static string?[] CreateActLabels()
    {
        var result = new string?[LevelEntries.Length];
        for (var i = 0; i < LevelEntries.Length; i++)
        {
            string raw = LevelEntries[i];
            int separatorIndex = raw.IndexOf(EntrySeparator);
            result[i] = separatorIndex >= 0 ? raw[(separatorIndex + 1)..] : null;
        }

        return result;
    }

    private static string[] CreateHexStrings()
    {
        var result = new string[HexEntryCount];
        for (var i = 0; i < result.Length; i++)
            result[i] = i.ToString("X2", CultureInfo.InvariantCulture);
        return result;
    }

    private static string[] CreateSoundTestStrings()
    {
        var result = new string[HexEntryCount];
        for (var i = 0; i < result.Length; i++)
            result[i] = string.Create(CultureInfo.InvariantCulture, $"SOUND TEST  *{i:X2}*");
        return result;
    }
}
