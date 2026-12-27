using Framework.Core;
using Framework.Input;
using Framework.Window;

namespace Framework.Save;

public static class Settings
{
    public const float MinTouchControlsOpacity = 0.1f;
    public const float MaxTouchControlsOpacity = 1.0f;
    public const float DefaultTouchControlsOpacity = 0.5f;
    public const int MinSimulationRate = 60;
    public const int MaxSimulationRate = 600;
    private const int DefaultWindowScale = 2;
    private const int DefaultTargetFrameRate = 60;
    private const int DefaultSimulationRate = 0;
    private const int DefaultNetworkRole = 1;
    private const float TouchOpacityEpsilon = 0.0001f;
    private const string DefaultLanTargetAddress = "127.0.0.1:24680";

    /// <summary>
    ///     Configured window aspect ratio; defaults to <see cref="Core.AspectRatio.Auto" />.
    /// </summary>
    public static AspectRatio AspectRatio { get; set; } = AspectRatio.Auto;

    public static bool LoadOnStart { get; set; } = true;
    public static bool GamepadRumble { get; set; }
    public static ControlBindingsProfile Controls { get; } = new();

    /// <summary>
    ///     Opacity of the on-screen touch controls overlay in the range [0.1, 1.0].
    /// </summary>
    public static float TouchControlsOpacity
    {
        get;
        set
        {
            float clamped = Math.Clamp(value, MinTouchControlsOpacity, MaxTouchControlsOpacity);
            if (MathF.Abs(field - clamped) <= TouchOpacityEpsilon) return;
            field = clamped;
            TouchControlsOpacityChanged?.Invoke();
        }
    } = DefaultTouchControlsOpacity;

    public static float MusicVolume { get; set; } = 0.5f;
    public static float SfxVolume { get; set; } = 0.5f;
    public static int WindowScale { get; set; } = DefaultWindowScale;
    public static ScaleMode ScaleMode { get; set; } = ScaleMode.Fit;
    public static bool VSync { get; set; } = true;

    /// <summary>
    ///     Configured display window presentation mode (default <see cref="Window.WindowMode.Borderless" />).
    /// </summary>
    public static WindowMode WindowMode { get; set; } = WindowMode.Borderless;

    /// <summary>
    ///     Whether room scenes are loaded asynchronously on background threads.
    /// </summary>
    public static bool ThreadedSceneLoading { get; set; } = true;

    /// <summary>
    ///     Physics simulation tick rate in ticks per second (0 for sync with frame limit or monitor refresh rate).
    /// </summary>
    public static int SimulationRate { get; set; } = DefaultSimulationRate;

    /// <summary>
    ///     Target render frame rate limit in frames per second (0 for unlimited).
    /// </summary>
    public static int TargetFrameRate
    {
        get;
        set
        {
            field = value;
            if (SimulationRate <= 0)
                ApplySimulationRate();
        }
    } = DefaultTargetFrameRate;

    /// <summary>
    ///     Last configured LAN client target address (default "127.0.0.1:24680").
    /// </summary>
    public static string LanTargetAddress { get; set; } = DefaultLanTargetAddress;

    /// <summary>
    ///     Selected network multiplayer mode (0 = LAN, 1 = Steam).
    /// </summary>
    public static int NetworkMode { get; set; }

    /// <summary>
    ///     Selected network multiplayer role (1 = Host, 2 = Client).
    /// </summary>
    public static int NetworkRole { get; set; } = DefaultNetworkRole;

    /// <summary>
    ///     Last configured Steam target host ID.
    /// </summary>
    public static string SteamTargetId { get; set; } = string.Empty;

    /// <summary>
    ///     Returns the effective physics simulation tick rate, resolving sync mode against the frame limit or monitor
    ///     refresh rate.
    /// </summary>
    public static int GetEffectiveSimulationRate()
    {
        if (SimulationRate > 0)
            return Math.Clamp(SimulationRate, MinSimulationRate, MaxSimulationRate);

        int monitorRate = WindowManager.GetMonitorRefreshRate();
        int targetFps = TargetFrameRate > 0 ? TargetFrameRate : monitorRate;
        return Math.Clamp(targetFps, MinSimulationRate, MaxSimulationRate);
    }

    /// <summary>
    ///     Applies the physics simulation tick rate.
    /// </summary>
    public static void ApplySimulationRate(Game? game = null) =>
        (game ?? Game.Current).SetPhysicsTickRate(GetEffectiveSimulationRate());

    /// <summary>
    ///     Occurs when <see cref="TouchControlsOpacity" /> changes.
    /// </summary>
    public static event Action? TouchControlsOpacityChanged;
}
