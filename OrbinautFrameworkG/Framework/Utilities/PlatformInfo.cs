using System.Runtime.InteropServices;

namespace Framework.Utilities;

/// <summary>
///     Provides runtime platform detection and test overrides.
/// </summary>
public static class PlatformInfo
{
    public static bool IsDesktopPlatform =>
        OperatingSystem.IsWindows() || OperatingSystem.IsLinux() || OperatingSystem.IsMacOS();

    public static bool? IsWebPlatformOverride { get; set; }

    public static bool IsWebPlatform => IsWebPlatformOverride ?? OperatingSystem.IsBrowser();

    public static bool? IsMobilePlatformOverride { get; set; }

    public static bool IsMobilePlatform =>
        IsMobilePlatformOverride ?? (OperatingSystem.IsAndroid() || OperatingSystem.IsIOS());

    public static bool? SupportsSteamCoOpOverride { get; set; }

    public static bool IsSteamworksCompiledIn =>
#if ENABLE_STEAMWORKS
        true;
#else
        false;
#endif

    public static bool SupportsNetworkCoOp => !IsWebPlatform;

    public static bool SupportsSteamCoOp =>
        SupportsSteamCoOpOverride ?? IsSteamSupportedOnPlatform(
            IsDesktopPlatform,
            IsWebPlatform,
            IsMobilePlatform,
            OperatingSystem.IsWindows(),
            RuntimeInformation.ProcessArchitecture,
            IsSteamworksCompiledIn);

    public static bool IsSteamSupportedOnPlatform(
        bool isDesktop,
        bool isWeb,
        bool isMobile,
        bool isWindows,
        Architecture processArchitecture,
        bool steamworksCompiledIn) =>
        steamworksCompiledIn &&
        isDesktop &&
        !isWeb &&
        !isMobile &&
        processArchitecture is Architecture.X64 or Architecture.Arm64 &&
        !(isWindows && processArchitecture == Architecture.Arm64);
}
