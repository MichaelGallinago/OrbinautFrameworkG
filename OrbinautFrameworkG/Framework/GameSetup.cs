using Framework.Core;
using Framework.Localization;
using Framework.Player.Enums;
using Framework.Save;
using Framework.Social;
using Framework.Window;
using Godot;

namespace Framework;

public static class GameSetup
{
    private const int DefaultLifeCount = 3;

    private static bool _initialized;

    public static GameplayRules Rules { get; } = new();

    /// <summary>
    ///     Default main player character applied when loading directly into a stage.
    /// </summary>
    public static PlayerCharacter PlayerMain { get; set; } = PlayerCharacter.Sonic;

    /// <summary>
    ///     Default CPU partner character applied when loading directly into a stage.
    /// </summary>
    public static PlayerCharacter PlayerCpu { get; set; } = PlayerCharacter.Tails;

    /// <summary>
    ///     Default continue count applied when loading directly into a stage.
    /// </summary>
    public static int ContinueCount { get; set; }

    /// <summary>
    ///     Default Chaos Emerald count applied when loading directly into a stage.
    /// </summary>
    public static int EmeraldCount { get; set; }

    /// <summary>
    ///     Default score applied when loading directly into a stage.
    /// </summary>
    public static int ScoreCount { get; set; }

    /// <summary>
    ///     Default life count applied when loading directly into a stage.
    /// </summary>
    public static int LifeCount { get; set; } = DefaultLifeCount;

    public static bool DevMode { get; set; } = true;

    /// <summary>
    ///     Enables debug mode when <see cref="DevMode" /> is disabled.
    /// </summary>
    public static bool EnableDebugMode { get; set; }

    public static string? WindowName { get; set; }

    public static void EnsureInitialized(Game game)
    {
        if (_initialized) return;
        _initialized = true;

        SaveSystem.LoadSettings();

        Settings.ApplySimulationRate(game);
        Engine.MaxFps = Settings.TargetFrameRate;
        ApplyWindowSettings();
        DiscordRpcSystem.Initialize();
        DisableNavigation2D();
        game.SyncAudioVolumes();
    }

    public static void ApplyTo(Game game)
    {
        game.Rules.CopyFrom(Rules);

        GameSessionState session = game.Session;
        session.PlayerMain = PlayerMain;
        session.PlayerCpu = PlayerCpu;
        session.ContinueCount = ContinueCount;
        session.EmeraldCount = EmeraldCount;
        session.ScoreCount = ScoreCount;
        session.LifeCount = LifeCount;

        game.DevMode = DevMode;
        game.EnableDebugMode = EnableDebugMode;
        int effectiveSimulationRate = Settings.GetEffectiveSimulationRate();
        if (game.PhysicsTickRate != effectiveSimulationRate)
            game.SetPhysicsTickRate(effectiveSimulationRate);
    }

    private static void DisableNavigation2D()
    {
        foreach (Rid map in NavigationServer2D.GetMaps())
            NavigationServer2D.MapSetActive(map, false);
    }

    private static void ApplyWindowSettings()
    {
        string title = string.IsNullOrEmpty(WindowName) ? Loc.Window.Title : WindowName;
        if (DevMode)
            title += Loc.Window.TitleDevSuffix;

        WindowManager.SetTitle(title);
        WindowManager.Startup();
    }
}
