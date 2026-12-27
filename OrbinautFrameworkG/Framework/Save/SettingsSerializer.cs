using System.Globalization;
using System.Text;
using Framework.Core;
using Framework.Input;
using Framework.Window;
using Godot;

namespace Framework.Save;

/// <summary>
///     Serialises and deserialises <see cref="Settings" /> in INI format.
/// </summary>
public static class SettingsSerializer
{
    private const string InputSection = "INPUT";
    private const string AudioSection = "AUDIO";
    private const string VideoSection = "VIDEO";
    private const string NetworkSection = "NETWORK";
    private const string ControlsKeyboardSection = "CONTROLS_KEYBOARD";
    private const string ControlsMouseSection = "CONTROLS_MOUSE";
    private const string ControlsGamepadDefaultSection = "CONTROLS_GAMEPAD_DEFAULT";
    private const string ControlsGamepadSectionPrefix = "CONTROLS_GAMEPAD:";

    private const string GamepadRumbleKey = "gamepadRumble";
    private const string TouchControlsOpacityKey = "touchControlsOpacity";
    private const string BgmVolumeKey = "bgmVolume";
    private const string SfxVolumeKey = "sfxVolume";
    private const string WindowScaleKey = "windowScale";
    private const string ScaleModeKey = "scaleMode";
    private const string AspectRatioKey = "aspectRatio";
    private const string VSyncKey = "vSync";
    private const string WindowModeKey = "windowMode";
    private const string SimulationRateKey = "simulationRate";
    private const string TargetFrameRateKey = "targetFrameRate";
    private const string ThreadedLoadingKey = "threadedLoading";
    private const string LanTargetAddressKey = "lanTargetAddress";
    private const string NetworkModeKey = "networkMode";
    private const string NetworkRoleKey = "networkRole";
    private const string SteamTargetIdKey = "steamTargetId";
    private const int SettingsBuilderCapacity = 256;
    private const char SectionKeySeparator = '\u0001';

    private static readonly string[] ControlActionKeys =
    [
        "up", "down", "left", "right", "action1", "action2", "action3", "start"
    ];

    private static readonly UTF8Encoding Utf8NoBom = new(false);

    public static byte[] Build()
    {
        StringBuilder builder = new(SettingsBuilderCapacity);
        string section = string.Empty;

        AppendSetting(builder, ref section, VideoSection, WindowModeKey, ToIniReal((int)WindowManager.Mode));
        AppendSetting(builder, ref section, VideoSection, VSyncKey, ToIniBool(Settings.VSync));
        AppendSetting(builder, ref section, VideoSection, AspectRatioKey,
            '"' + Settings.AspectRatio.ToString() + '"');
        AppendSetting(builder, ref section, VideoSection, WindowScaleKey, ToIniReal(Settings.WindowScale));
        AppendSetting(builder, ref section, VideoSection, ScaleModeKey, ToIniReal((int)Settings.ScaleMode));
        AppendSetting(builder, ref section, VideoSection, SimulationRateKey, ToIniReal(Settings.SimulationRate));
        AppendSetting(builder, ref section, VideoSection, TargetFrameRateKey, ToIniReal(Settings.TargetFrameRate));
        AppendSetting(builder, ref section, VideoSection, ThreadedLoadingKey,
            ToIniBool(Settings.ThreadedSceneLoading));
        AppendSetting(builder, ref section, AudioSection, SfxVolumeKey, ToIniReal(Settings.SfxVolume));
        AppendSetting(builder, ref section, AudioSection, BgmVolumeKey, ToIniReal(Settings.MusicVolume));
        AppendSetting(builder, ref section, InputSection, GamepadRumbleKey,
            ToIniBool(Settings.GamepadRumble));
        AppendSetting(builder, ref section, InputSection, TouchControlsOpacityKey,
            ToIniReal(Settings.TouchControlsOpacity));
        AppendSetting(builder, ref section, NetworkSection, LanTargetAddressKey,
            '"' + Settings.LanTargetAddress + '"');
        AppendSetting(builder, ref section, NetworkSection, NetworkModeKey, ToIniReal(Settings.NetworkMode));
        AppendSetting(builder, ref section, NetworkSection, NetworkRoleKey, ToIniReal(Settings.NetworkRole));
        AppendSetting(builder, ref section, NetworkSection, SteamTargetIdKey, '"' + Settings.SteamTargetId + '"');

        AppendControls(builder, ref section);

        return Utf8NoBom.GetBytes(builder.ToString());
    }

    public static void Parse(byte[] content)
    {
        Dictionary<string, string> entries = ParseIni(content);

        Settings.GamepadRumble = ReadBool(entries, InputSection, GamepadRumbleKey, Settings.GamepadRumble);
        Settings.TouchControlsOpacity = Math.Clamp(
            ReadReal(entries, InputSection, TouchControlsOpacityKey, Settings.TouchControlsOpacity),
            Settings.MinTouchControlsOpacity,
            Settings.MaxTouchControlsOpacity);
        Settings.MusicVolume = ReadReal(entries, AudioSection, BgmVolumeKey, Settings.MusicVolume);
        Settings.SfxVolume = ReadReal(entries, AudioSection, SfxVolumeKey, Settings.SfxVolume);
        Settings.WindowScale = (int)ReadReal(entries, VideoSection, WindowScaleKey, Settings.WindowScale);
        var rawScaleMode = (int)ReadReal(entries, VideoSection, ScaleModeKey, (int)Settings.ScaleMode);
        Settings.ScaleMode = Enum.IsDefined((ScaleMode)rawScaleMode)
            ? (ScaleMode)rawScaleMode
            : ScaleMode.Fit;
        Settings.VSync = ReadBool(entries, VideoSection, VSyncKey, Settings.VSync);
        var rawWindowMode = (int)ReadReal(entries, VideoSection, WindowModeKey, (int)Settings.WindowMode);
        Settings.WindowMode = Enum.IsDefined((WindowMode)rawWindowMode)
            ? (WindowMode)rawWindowMode
            : WindowMode.Borderless;

        var rawSimulationRate = (int)ReadReal(entries, VideoSection, SimulationRateKey, Settings.SimulationRate);
        Settings.SimulationRate = rawSimulationRate <= 0
            ? 0
            : Math.Clamp(rawSimulationRate, Settings.MinSimulationRate, Settings.MaxSimulationRate);
        Settings.TargetFrameRate = Math.Max(
            0,
            (int)ReadReal(entries, VideoSection, TargetFrameRateKey, Settings.TargetFrameRate));

        Settings.ThreadedSceneLoading =
            ReadBool(entries, VideoSection, ThreadedLoadingKey, Settings.ThreadedSceneLoading);
        Settings.LanTargetAddress = ReadString(
            entries,
            NetworkSection,
            LanTargetAddressKey,
            Settings.LanTargetAddress);
        Settings.NetworkMode = (int)ReadReal(
            entries,
            NetworkSection,
            NetworkModeKey,
            Settings.NetworkMode);
        Settings.NetworkRole = (int)ReadReal(
            entries,
            NetworkSection,
            NetworkRoleKey,
            Settings.NetworkRole);
        Settings.SteamTargetId = ReadString(
            entries,
            NetworkSection,
            SteamTargetIdKey,
            Settings.SteamTargetId,
            true);

        if (entries.TryGetValue(SectionKey(VideoSection, AspectRatioKey), out string? aspectText) &&
            AspectRatio.TryParse(aspectText, out AspectRatio parsedRatio))
            Settings.AspectRatio = parsedRatio;

        ParseControls(entries);
        InputSystem.RefreshBindings();

        WindowManager.SetVsync(Settings.VSync);
        WindowManager.SetScaleMode(Settings.ScaleMode);
        WindowManager.SetAspectRatio(Settings.AspectRatio);
        Engine.MaxFps = Settings.TargetFrameRate;
        Settings.ApplySimulationRate();
    }

    private static void AppendSetting(
        StringBuilder builder, ref string currentSection, string section, string key, string value)
    {
        if (section != currentSection)
        {
            builder.Append('[').Append(section).Append("]\r\n");
            currentSection = section;
        }

        builder.Append(key).Append('=').Append(value).Append("\r\n");
    }

    private static Dictionary<string, string> ParseIni(byte[] content)
    {
        Dictionary<string, string> entries = new(StringComparer.Ordinal);
        string section = string.Empty;

        string[] lines = Utf8NoBom.GetString(content).Split('\n');
        foreach (string rawLine in lines)
            ParseLine(rawLine.TrimEnd('\r'), ref section, entries);

        return entries;
    }

    private static void ParseLine(string line, ref string section, Dictionary<string, string> entries)
    {
        line = line.Trim();
        if (line.Length == 0) return;

        if (line[0] == '[' && line[^1] == ']')
        {
            section = line[1..^1].Trim();
            return;
        }

        int separator = line.IndexOf('=');
        if (separator <= 0) return;

        string key = line[..separator].Trim();
        string value = UnquoteValue(line[(separator + 1)..].Trim());
        if (key.Length == 0) return;

        entries[SectionKey(section, key)] = value;
    }

    private static string SectionKey(string section, string key) =>
        section.Length == 0 ? key : section + SectionKeySeparator + key;

    private static bool ReadBool(
        Dictionary<string, string> entries, string section, string key, bool fallback) =>
        ReadReal(entries, section, key, fallback ? 1f : 0f) != 0f;

    private static float ReadReal(
        Dictionary<string, string> entries, string section, string key, float fallback)
    {
        if (!entries.TryGetValue(SectionKey(section, key), out string? value)) return fallback;

        return float.TryParse(
            value,
            NumberStyles.Float,
            CultureInfo.InvariantCulture,
            out float result)
            ? result
            : fallback;
    }

    private static string ReadString(
        Dictionary<string, string> entries, string section, string key, string fallback, bool allowEmpty = false)
    {
        if (!entries.TryGetValue(SectionKey(section, key), out string? value)) return fallback;

        string trimmed = value.Trim();
        return allowEmpty || trimmed.Length > 0 ? trimmed : fallback;
    }

    private static string ToIniBool(bool value) => ToIniReal(value ? 1f : 0f);

    private static string ToIniReal(float value) =>
        '"' + value.ToString("F6", CultureInfo.InvariantCulture) + '"';

    private static string UnquoteValue(string value)
    {
        if (value.Length < 2 || value[0] != '"' || value[^1] != '"') return value;

        return value[1..^1].Trim();
    }

    private static void AppendControls(StringBuilder builder, ref string currentSection)
    {
        ControlBindingsProfile controls = Settings.Controls;
        if (!controls.IsDefaultKeyboard())
            AppendBindingTable(builder, ref currentSection, ControlsKeyboardSection, controls.Keyboard);

        if (!controls.IsDefaultMouse())
            AppendBindingTable(builder, ref currentSection, ControlsMouseSection, controls.Mouse);

        if (!controls.IsDefaultGamepad())
            AppendBindingTable(builder, ref currentSection, ControlsGamepadDefaultSection, controls.DefaultGamepad);

        if (controls.GamepadProfiles.Count == 0) return;

        List<string> sortedIds = [.. controls.GamepadProfiles.Keys];
        sortedIds.Sort(StringComparer.Ordinal);
        foreach (string profileId in sortedIds)
        {
            InputBindingTable table = controls.GamepadProfiles[profileId];
            if (table.ContentEquals(controls.DefaultGamepad) && controls.IsDefaultGamepad()) continue;
            AppendBindingTable(builder, ref currentSection, ControlsGamepadSectionPrefix + profileId, table);
        }
    }

    private static void AppendBindingTable(
        StringBuilder builder,
        ref string currentSection,
        string section,
        InputBindingTable table)
    {
        for (var i = 0; i < ControlActionKeys.Length; i++)
            AppendSetting(
                builder,
                ref currentSection,
                section,
                ControlActionKeys[i],
                '"' + table.SerializeAction((InputAction)i) + '"');
    }

    private static void ParseControls(Dictionary<string, string> entries)
    {
        ControlBindingsProfile controls = Settings.Controls;
        controls.ResetToDefaults();

        ParseBindingTable(entries, ControlsKeyboardSection, controls.Keyboard);
        ParseBindingTable(entries, ControlsMouseSection, controls.Mouse);
        ParseBindingTable(entries, ControlsGamepadDefaultSection, controls.DefaultGamepad);

        HashSet<string>? gamepadProfileIds = null;
        foreach (string key in entries.Keys)
        {
            int separatorIndex = key.IndexOf(SectionKeySeparator);
            if (separatorIndex <= ControlsGamepadSectionPrefix.Length) continue;
            if (!key.AsSpan(0, separatorIndex).StartsWith(ControlsGamepadSectionPrefix, StringComparison.Ordinal))
                continue;

            string profileId = key[ControlsGamepadSectionPrefix.Length..separatorIndex];
            if (profileId.Length == 0) continue;

            gamepadProfileIds ??= new HashSet<string>(StringComparer.Ordinal);
            gamepadProfileIds.Add(profileId);
        }

        if (gamepadProfileIds is null) return;

        foreach (string profileId in gamepadProfileIds)
        {
            InputBindingTable table = controls.GetOrCreateGamepadTable(profileId);
            ParseBindingTable(entries, ControlsGamepadSectionPrefix + profileId, table);
        }
    }

    private static void ParseBindingTable(
        Dictionary<string, string> entries,
        string section,
        InputBindingTable table)
    {
        for (var i = 0; i < ControlActionKeys.Length; i++)
        {
            if (!entries.TryGetValue(SectionKey(section, ControlActionKeys[i]), out string? serialized))
                continue;

            table.DeserializeAction((InputAction)i, serialized);
        }
    }
}
