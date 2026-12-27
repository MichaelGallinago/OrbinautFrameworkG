using System.Globalization;

namespace Framework.Save;

public static class SaveSystem
{
    private const string SaveNamePrefix = "save";
    private const string SaveNameSuffix = ".bin";
    private const string SettingsName = "config.ini";

    public static SaveData Current { get; set; }

    /// <summary>
    ///     Saves game data to the specified save slot.
    /// </summary>
    public static void SaveData(int slot)
    {
        if (slot < 0) return;

        var buffer = new byte[Save.SaveData.Size];
        Current.WriteTo(buffer);
        SaveStorage.WriteFile(SaveName(slot), buffer);
    }

    /// <summary>
    ///     Loads the saved data for the specified slot.
    /// </summary>
    public static bool LoadData(int slot)
    {
        if (slot < 0) return false;

        if (!SaveStorage.TryReadFile(SaveName(slot), out byte[] content) ||
            !Save.SaveData.TryReadFrom(content, out SaveData data))
            return false;

        Current = data;
        return true;
    }

    /// <summary>
    ///     Checks if saved data exists for the specified slot.
    /// </summary>
    public static SaveDataState CheckData(int slot)
    {
        if (slot < 0 || !SaveStorage.TryReadFile(SaveName(slot), out byte[] content) || content.Length == 0)
            return SaveDataState.Empty;

        int progressFlag = content[0];
        return progressFlag == Save.SaveData.GameProgressMax ? SaveDataState.Clear : SaveDataState.Exists;
    }

    /// <summary>
    ///     Deletes the saved data for the specified slot.
    /// </summary>
    public static void DeleteData(int slot)
    {
        if (slot < 0) return;

        SaveStorage.DeleteFile(SaveName(slot));
    }

    /// <summary>
    ///     Saves settings to the configuration file ("config.ini").
    /// </summary>
    public static void SaveSettings() => SaveStorage.WriteFile(SettingsName, SettingsSerializer.Build());

    /// <summary>
    ///     Loads the configuration file ("config.ini").
    /// </summary>
    public static void LoadSettings()
    {
        if (!Settings.LoadOnStart) return;
        if (!SaveStorage.TryReadFile(SettingsName, out byte[] content)) return;

        SettingsSerializer.Parse(content);
    }

    /// <summary>
    ///     Deletes the configuration file ("config.ini").
    /// </summary>
    public static void DeleteSettings() => SaveStorage.DeleteFile(SettingsName);

    public static void Flush() => SaveStorage.Flush();

    private static string SaveName(int slot) =>
        SaveNamePrefix + slot.ToString(CultureInfo.InvariantCulture) + SaveNameSuffix;
}
