using Framework.Core;
using Framework.Input;
using Framework.Localization;
using Framework.Save;
using Framework.Utilities;
using Framework.Window;
using Godot;

namespace Framework.Rooms.DeveloperMenu;

public static class DevMenuSettings
{
    private const float RumblePreviewDuration = 0.15f;
    private const float MinAudioVolume = 0.001f;
    private const float MaxAudioVolume = 0.999f;
    private const float AudioVolumeStep = 0.05f;
    private const float PercentMultiplier = 100f;
    private const int MinTouchOpacityPercent = 10;
    private const int MaxTouchOpacityPercent = 100;
    private const int TouchOpacityStepPercent = 10;
    private const int MaxEntryCount = 12;

    private static readonly int[] FrameLimitSteps = [0, 30, 60, 75, 90, 120, 144, 165, 240, 300, 320, 360, 480, 600];
    private static readonly int[] SimulationRateSteps = [60, 75, 90, 120, 144, 165, 240, 300, 320, 360, 480, 600];

    public static bool IsFrameLimitMonitor { get; set; }

    public static int GetMonitorRefreshRate() => WindowManager.GetMonitorRefreshRate();

    /// <summary>
    ///     Determines whether <paramref name="optionId" /> refers to the controls submenu entry.
    /// </summary>
    public static bool IsControlsOption(int optionId)
    {
        Span<SettingOption> options = stackalloc SettingOption[MaxEntryCount];
        int count = FillOptions(options);
        return (uint)optionId < (uint)count && options[optionId] == SettingOption.Controls;
    }

    /// <summary>
    ///     Builds the initial formatted settings entries for the current platform and input capabilities.
    /// </summary>
    public static string[] CreateDefaultEntries()
    {
        Span<SettingOption> options = stackalloc SettingOption[MaxEntryCount];
        int count = FillOptions(options);
        var entries = new string[count];
        RefreshEntries(entries);
        return entries;
    }

    public static void HandleInput(
        DevMenu menu,
        Game game,
        int optionId,
        bool left,
        bool right,
        AudioStream? actClearBgm,
        AudioStream? ringRightSound,
        AudioStream? ringLeftSound)
    {
        Span<SettingOption> options = stackalloc SettingOption[MaxEntryCount];
        int count = FillOptions(options);
        if ((uint)optionId < (uint)count)
            switch (options[optionId])
            {
                case SettingOption.GamepadRumble:
                    Settings.GamepadRumble = !Settings.GamepadRumble;
                    if (Settings.GamepadRumble)
                        game.Input.SetRumble(0, RumblePreviewDuration, InputSystem.RumbleMedium);
                    break;

                case SettingOption.BgmVolume: HandleMusicVolume(game, left, right, actClearBgm); break;
                case SettingOption.SfxVolume: HandleSfxVolume(game, left, right, ringRightSound, ringLeftSound); break;
                case SettingOption.AspectRatio: HandleAspectRatio(left, right); break;
                case SettingOption.WindowScale: HandleWindowScale(left, right); break;
                case SettingOption.ScaleMode: HandleScaleMode(left, right); break;
                case SettingOption.WindowMode: HandleWindowMode(left, right); break;
                case SettingOption.Vsync: HandleVSync(left, right); break;
                case SettingOption.FrameLimit: HandleFrameLimit(game, left, right); break;
                case SettingOption.SimulationRate: HandleSimulationRate(game, left, right); break;
                case SettingOption.TouchOpacity: HandleTouchOpacity(left, right); break;
            }

        RefreshEntries(menu.GetCategoryMutableEntries(DevMenu.SettingsCategoryIndex));
    }

    public static void RefreshEntries(IList<string> entries)
    {
        Span<SettingOption> options = stackalloc SettingOption[MaxEntryCount];
        int count = FillOptions(options);
        ResizeEntries(entries, count);

        for (var i = 0; i < count; i++)
            entries[i] = FormatOption(options[i]);
    }

    private static int FillOptions(Span<SettingOption> options)
    {
        var count = 0;
        options[count++] = SettingOption.Controls;
        options[count++] = SettingOption.GamepadRumble;
        options[count++] = SettingOption.BgmVolume;
        options[count++] = SettingOption.SfxVolume;

        if (!PlatformInfo.IsMobilePlatform)
        {
            if (!PlatformInfo.IsWebPlatform)
            {
                options[count++] = SettingOption.AspectRatio;
                options[count++] = SettingOption.WindowScale;
                options[count++] = SettingOption.ScaleMode;
            }

            options[count++] = SettingOption.WindowMode;

            if (!PlatformInfo.IsWebPlatform)
                options[count++] = SettingOption.Vsync;
        }

        options[count++] = SettingOption.FrameLimit;
        options[count++] = SettingOption.SimulationRate;

        if (VirtualControls.IsTouchAvailable)
            options[count++] = SettingOption.TouchOpacity;

        return count;
    }

    private static void ResizeEntries(IList<string> entries, int count)
    {
        if (entries.IsReadOnly) return;

        while (entries.Count < count)
            entries.Add(string.Empty);

        while (entries.Count > count)
            entries.RemoveAt(entries.Count - 1);
    }

    private static string FormatOption(SettingOption option)
    {
        string trueText = Loc.DevMenuSettings.True;
        string falseText = Loc.DevMenuSettings.False;

        return option switch
        {
            SettingOption.Controls => Loc.DevMenuSettings.Controls,
            SettingOption.GamepadRumble =>
                $"{Loc.DevMenuSettings.GamepadRumble}: {(Settings.GamepadRumble ? trueText : falseText)}",
            SettingOption.BgmVolume =>
                $"{Loc.DevMenuSettings.BgmVolume}: {MathF.Round(Settings.MusicVolume * PercentMultiplier)}%",
            SettingOption.SfxVolume =>
                $"{Loc.DevMenuSettings.SfxVolume}: {MathF.Round(Settings.SfxVolume * PercentMultiplier)}%",
            SettingOption.AspectRatio => FormatAspectRatio(),
            SettingOption.WindowScale => FormatWindowScale(),
            SettingOption.ScaleMode =>
                $"{Loc.DevMenuSettings.ScaleMode}: {FormatScaleMode(Settings.ScaleMode)}",
            SettingOption.WindowMode =>
                $"{Loc.DevMenuSettings.WindowMode}: {FormatWindowMode()}",
            SettingOption.Vsync =>
                $"{Loc.DevMenuSettings.Vsync}: {(Settings.VSync ? trueText : falseText)}",
            SettingOption.FrameLimit =>
                $"{Loc.DevMenuSettings.FrameLimit}: {(Settings.TargetFrameRate <= 0
                    ? Loc.DevMenuSettings.Unlimited
                    : $"{Settings.TargetFrameRate} FPS")}",
            SettingOption.SimulationRate =>
                $"{Loc.DevMenuSettings.SimulationRate}: {(Settings.SimulationRate <= 0
                    ? Loc.DevMenuSettings.Sync
                    : $"{Settings.SimulationRate} HZ")}",
            SettingOption.TouchOpacity =>
                $"{Loc.DevMenuSettings.TouchOpacity}: " +
                $"{MathF.Round(Settings.TouchControlsOpacity * PercentMultiplier)}%",
            _ => string.Empty
        };
    }

    private static string FormatAspectRatio()
    {
        Vector2I resolution = WindowManager.GetTargetMinResolution(Settings.AspectRatio);
        string name = Settings.AspectRatio.IsAuto
            ? Loc.DevMenuSettings.Auto
            : Settings.AspectRatio.FormattedName;
        return $"{Loc.DevMenuSettings.AspectRatio}: {name} ({resolution.X}x{resolution.Y})";
    }

    private static string FormatWindowMode() => WindowManager.Mode switch
    {
        WindowMode.Windowed => Loc.DevMenuSettings.Windowed,
        WindowMode.Borderless when !PlatformInfo.IsWebPlatform => Loc.DevMenuSettings.Borderless,
        _ => Loc.DevMenuSettings.Fullscreen
    };

    private static string FormatScaleMode(ScaleMode mode) => mode switch
    {
        ScaleMode.Stretch => Loc.DevMenuSettings.ScaleModeStretch,
        ScaleMode.Fit => Loc.DevMenuSettings.ScaleModeFit,
        _ => Loc.DevMenuSettings.ScaleModeInteger
    };

    private static string FormatWindowScale()
    {
        Vector2I scaledResolution = Settings.AspectRatio.GetScaledResolution(Settings.WindowScale);
        string title = Loc.DevMenuSettings.WindowScale;
        return $"{title}: {Settings.WindowScale}X ({scaledResolution.X}x{scaledResolution.Y})";
    }

    private static void HandleTouchOpacity(bool left, bool right)
    {
        var currentPercent = (int)MathF.Round(Settings.TouchControlsOpacity * PercentMultiplier);
        int delta = left ? -TouchOpacityStepPercent : right ? TouchOpacityStepPercent : 0;
        int nextPercent = Math.Clamp(currentPercent + delta, MinTouchOpacityPercent, MaxTouchOpacityPercent);
        if (nextPercent != currentPercent)
            Settings.TouchControlsOpacity = nextPercent / PercentMultiplier;
    }

    private static bool AdjustAudioVolume(ref float volume, bool left, bool right)
    {
        float delta = left && volume > MinAudioVolume ? -AudioVolumeStep
            : right && volume < MaxAudioVolume ? AudioVolumeStep
            : 0f;
        if (delta == 0f) return false;

        volume = MathF.Round(MathG.Clamp01(volume + delta) * PercentMultiplier) / PercentMultiplier;
        return true;
    }

    private static void HandleMusicVolume(Game game, bool left, bool right, AudioStream? actClearBgm)
    {
        float volume = Settings.MusicVolume;
        if (!AdjustAudioVolume(ref volume, left, right)) return;

        Settings.MusicVolume = volume;
        if (game.Audio is null) return;

        game.Audio.MusicVolume = volume;
        if (actClearBgm is not null)
            game.Audio.PlayBgm(actClearBgm);
    }

    private static void HandleSfxVolume(
        Game game,
        bool left,
        bool right,
        AudioStream? ringRightSound,
        AudioStream? ringLeftSound)
    {
        float volume = Settings.SfxVolume;
        if (!AdjustAudioVolume(ref volume, left, right)) return;

        Settings.SfxVolume = volume;
        if (game.Audio is null || ringRightSound is null || ringLeftSound is null) return;

        game.Audio.SfxVolume = volume;
        game.Audio.PlayRing(ringRightSound, ringLeftSound);
    }

    private static void HandleAspectRatio(bool left, bool right)
    {
        int screen = DisplayServerUtils.IsHeadless ? -1 : DisplayServer.WindowGetCurrentScreen();
        AspectRatio[] ratios = AspectRatio.GetAvailableRatios(Settings.AspectRatio);
        int currentIndex = Array.IndexOf(ratios, Settings.AspectRatio);
        if (currentIndex < 0) currentIndex = 0;

        int nextIndex;
        if (left && currentIndex > 0)
            nextIndex = currentIndex - 1;
        else if (right && currentIndex < ratios.Length - 1)
            nextIndex = currentIndex + 1;
        else
            return;

        Settings.AspectRatio = ratios[nextIndex];
        WindowManager.SetAspectRatio(Settings.AspectRatio);
        if (!WindowManager.Fullscreen) return;

        int maxAllowed = Settings.AspectRatio.GetMaxScale(screen);
        if (Settings.WindowScale > maxAllowed)
            Settings.WindowScale = maxAllowed;
    }

    private static void HandleWindowScale(bool left, bool right)
    {
        int currentScreen = DisplayServerUtils.IsHeadless ? -1 : DisplayServer.WindowGetCurrentScreen();
        int maxScale = Settings.AspectRatio.GetMaxScale(currentScreen);
        int nextScale;
        if (left && Settings.WindowScale > AspectRatio.ScaleMin)
            nextScale = Settings.WindowScale - 1;
        else if (right && Settings.WindowScale < maxScale)
            nextScale = Settings.WindowScale + 1;
        else
            return;

        if (WindowManager.Fullscreen)
        {
            Settings.WindowScale = nextScale;
            return;
        }

        WindowManager.SetScale(nextScale);
    }

    private static void HandleScaleMode(bool left, bool right)
    {
        var current = (int)Settings.ScaleMode;
        if (left && current > (int)ScaleMode.Stretch)
            WindowManager.SetScaleMode((ScaleMode)(current - 1));
        else if (right && current < (int)ScaleMode.Integer)
            WindowManager.SetScaleMode((ScaleMode)(current + 1));
    }

    private static void HandleWindowMode(bool left, bool right)
    {
        if (PlatformInfo.IsWebPlatform)
        {
            bool isFullscreen = WindowManager.Fullscreen;
            if (left && isFullscreen)
                WindowManager.DisableFullscreen();
            else if (right && !isFullscreen)
                WindowManager.EnableFullscreen();
            return;
        }

        if (left)
        {
            if (WindowManager.Mode == WindowMode.Fullscreen)
                WindowManager.SetWindowMode(WindowMode.Borderless);
            else if (WindowManager.Mode == WindowMode.Borderless)
                WindowManager.SetWindowMode(WindowMode.Windowed);
        }
        else if (right)
        {
            if (WindowManager.Mode == WindowMode.Windowed)
                WindowManager.SetWindowMode(WindowMode.Borderless);
            else if (WindowManager.Mode == WindowMode.Borderless)
                WindowManager.SetWindowMode(WindowMode.Fullscreen);
        }
    }

    private static void HandleVSync(bool left, bool right)
    {
        if (left && Settings.VSync)
            WindowManager.SetVsync(false);
        else if (right && !Settings.VSync)
            WindowManager.SetVsync(true);
    }

    private static void HandleFrameLimit(Game game, bool left, bool right)
    {
        int monitorRefreshRate = GetMonitorRefreshRate();
        if (left)
        {
            if (IsFrameLimitMonitor) return;

            int current = Settings.TargetFrameRate;
            if (current <= 0)
            {
                IsFrameLimitMonitor = true;
                Settings.TargetFrameRate = monitorRefreshRate;
            }
            else
            {
                Settings.TargetFrameRate = StepDown(FrameLimitSteps, current, 0);
            }
        }
        else if (right)
        {
            if (IsFrameLimitMonitor)
            {
                IsFrameLimitMonitor = false;
                Settings.TargetFrameRate = 0;
            }
            else
            {
                Settings.TargetFrameRate = StepUp(FrameLimitSteps, Settings.TargetFrameRate);
            }
        }

        Engine.MaxFps = Settings.TargetFrameRate;
        Settings.ApplySimulationRate(game);
    }

    private static void HandleSimulationRate(Game game, bool left, bool right)
    {
        if (left)
        {
            if (Settings.SimulationRate <= 0) return;

            int current = Settings.SimulationRate;
            if (current <= SimulationRateSteps[0])
            {
                Settings.SimulationRate = 0;
                Settings.ApplySimulationRate(game);
            }
            else
            {
                Settings.SimulationRate = StepDown(SimulationRateSteps, current, current);
                game.SetPhysicsTickRate(Settings.SimulationRate);
            }
        }
        else if (right)
        {
            if (Settings.SimulationRate <= 0)
            {
                Settings.SimulationRate = SimulationRateSteps[0];
                game.SetPhysicsTickRate(Settings.SimulationRate);
            }
            else
            {
                Settings.SimulationRate = StepUp(SimulationRateSteps, Settings.SimulationRate);
                game.SetPhysicsTickRate(Settings.SimulationRate);
            }
        }
    }

    private static int StepDown(int[] steps, int current, int fallback)
    {
        for (int i = steps.Length - 1; i >= 0; i--)
            if (steps[i] < current)
                return steps[i];

        return fallback;
    }

    private static int StepUp(int[] steps, int current)
    {
        foreach (int step in steps)
            if (step > current)
                return step;

        return current;
    }

    private enum SettingOption : byte
    {
        Controls,
        GamepadRumble,
        BgmVolume,
        SfxVolume,
        AspectRatio,
        WindowScale,
        ScaleMode,
        WindowMode,
        Vsync,
        FrameLimit,
        SimulationRate,
        TouchOpacity
    }
}
