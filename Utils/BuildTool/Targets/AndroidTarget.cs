using System.IO.Compression;
using BuildTool.Common;

namespace BuildTool.Targets;

public sealed class AndroidTarget : GodotExportTarget
{
    private string? _adbExe;
    private string? _jdkPath;
    private string? _keystorePath;
    private string? _ndkPath;
    private string? _sdkPath;

    public override string Name => "android";
    public override string Description => "Export Android APK build";
    public override IReadOnlyList<string> ReleaseArchitectures => ["arm64", "arm32", "x86_64", "x86"];
    protected override string PresetName => "Android";
    protected override string LogPrefix => "BuildAndroid";

    public override string GetRelativeOutDirName(string? architecture) =>
        string.IsNullOrWhiteSpace(architecture) || architecture == "arm64"
            ? "Android"
            : $"Android-{architecture}";

    public override void PrintHelp()
    {
        Console.WriteLine("Usage: dotnet run --project Utils/BuildTool -- android [options]\n");
        Console.WriteLine("Options:");
        Console.WriteLine(
            "  -OutDir <path>       Output directory for generated APK (default: Build/Android or Android-<arch>)");
        Console.WriteLine("  -Godot <path>        Path to Godot executable (auto-detected via GODOT_EXE or PATH)");
        Console.WriteLine(
            "  -SdkPath <path>      Path to Android SDK directory (auto-detected via ANDROID_HOME / ANDROID_SDK_ROOT)");
        Console.WriteLine(
            "  -NdkPath <path>      Path to Android NDK directory (auto-detected from SDK / ANDROID_NDK_HOME)");
        Console.WriteLine(
            "  -JdkPath <path>      Path to Java JDK directory (auto-detected via JAVA_HOME / known paths)");
        Console.WriteLine("  -Keystore <path>     Path to debug keystore (auto-detected or generated if omitted)");
        Console.WriteLine("  -Arch <arm64|arm32|arm|x86|x86_64|all> Target ABI (default: arm64 for size-optimisation)");
        Console.WriteLine("  -SkipAudio           Skip audio compression step");
        Console.WriteLine("  -Debug               Export debug build instead of release");
        Console.WriteLine("  -Install             Install APK to connected device via adb");
        Console.WriteLine("  -DryRun              Validate paths and environment without exporting");
        Console.WriteLine("  -Help, -h            Show this help message");
    }

    protected override bool ValidateAndConfigure(BuildOptions options)
    {
        string arch = string.IsNullOrWhiteSpace(options.Architecture) ? "arm64" : options.Architecture;
        arch = arch switch
        {
            "arm64-v8a" => "arm64",
            "armeabi-v7a" => "arm32",
            _ => arch
        };

        if (arch is not ("arm64" or "arm32" or "arm" or "x86" or "x86_64" or "all"))
        {
            ConsoleLog.Error(
                LogPrefix,
                $"Unsupported architecture '{arch}'. Expected arm64, arm32, arm, x86, x86_64, or all.");
            return false;
        }

        options.Architecture = arch;
        return true;
    }

    protected override string GetTargetOutputPath(BuildContext context) =>
        Path.Combine(context.OutDir, "OrbinautFrameworkG.apk");

    protected override bool Preflight(BuildContext context, out int exitCode)
    {
        _sdkPath = AndroidEnvironment.ResolveAndroidSdk(context.Options.SdkPath);
        if (_sdkPath is null)
        {
            ConsoleLog.Error(
                LogPrefix,
                "Android SDK directory not found. Specify via -SdkPath or ANDROID_HOME / ANDROID_SDK_ROOT.");
            exitCode = 1;
            return false;
        }

        _ndkPath = AndroidEnvironment.ResolveAndroidNdk(context.Options.NdkPath, _sdkPath);
        if (_ndkPath is null)
        {
            const string message =
                "Android NDK directory not found. Specify via -NdkPath or ensure NDK is installed inside Android SDK.";
            ConsoleLog.Error(LogPrefix, message);
            exitCode = 1;
            return false;
        }

        _jdkPath = AndroidEnvironment.ResolveJavaSdk(context.Options.JdkPath);
        if (_jdkPath is null)
        {
            ConsoleLog.Error(LogPrefix, "Java JDK directory not found. Specify via -JdkPath or JAVA_HOME.");
            exitCode = 1;
            return false;
        }

        _keystorePath = AndroidEnvironment.ResolveKeystore(context.Options.KeystorePath, _jdkPath);
        if (_keystorePath is null)
        {
            ConsoleLog.Error(LogPrefix, "Debug keystore not found and could not be generated.");
            exitCode = 1;
            return false;
        }

        _adbExe = AndroidEnvironment.ResolveAdb(_sdkPath);
        exitCode = 0;
        return true;
    }

    protected override void PrintBanner(BuildContext context)
    {
        ConsoleLog.Banner("Building size-optimised Android APK for OrbinautFrameworkG",
        [
            ("Target:", GetTargetOutputPath(context)),
            ("Godot:", context.GodotExe!),
            ("SDK:", _sdkPath!),
            ("NDK:", _ndkPath!),
            ("JDK:", _jdkPath!),
            ("Keystore:", _keystorePath!),
            ("Arch:", context.Options.Architecture!),
            ("Mode:", context.Options.DebugMode ? "Debug" : "Release"),
            ("ADB:", _adbExe ?? "(not found)")
        ]);
    }

    protected override bool PrepareForExport(BuildContext context, out int exitCode)
    {
        AndroidEnvironment.SyncGodotEditorSettings(
            context.GodotVersion,
            _sdkPath!,
            _ndkPath!,
            _jdkPath!,
            _keystorePath!);
        AndroidEnvironment.EnsureAndroidBuildTemplate(context.ProjectDir, context.GodotVersion);
        exitCode = 0;
        return true;
    }

    protected override IReadOnlyDictionary<string, string> GetPresetOptionOverrides(BuildContext context)
    {
        string arch = context.Options.Architecture!;
        bool arm64 = arch is "arm64" or "arm" or "all";
        bool arm32 = arch is "arm32" or "arm" or "all";
        bool x86 = arch is "x86" or "all";
        bool x8664 = arch is "x86_64" or "all";

        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["architectures/arm64-v8a"] = arm64 ? "true" : "false",
            ["architectures/armeabi-v7a"] = arm32 ? "true" : "false",
            ["architectures/x86"] = x86 ? "true" : "false",
            ["architectures/x86_64"] = x8664 ? "true" : "false",
            ["gradle_build/use_gradle_build"] = "true",
            ["gradle_build/compress_native_libraries"] = "true"
        };
    }

    protected override IReadOnlyDictionary<string, string> GetExportEnvironmentOverrides(BuildContext context) =>
        AndroidEnvironment.BuildKeystoreEnvironment(context.Options, _keystorePath!);

    protected override void PrintVerification(BuildContext context, string targetPath)
    {
        ConsoleLog.Step($"\n{VerifyStepLabel} Verifying APK...");
        if (!File.Exists(targetPath))
        {
            ConsoleLog.Error(LogPrefix, "Target APK not found.");
            return;
        }

        var fileInfo = new FileInfo(targetPath);
        double sizeMb = (double)fileInfo.Length / (1024 * 1024);

        Console.WriteLine($"\n  Output file:   {targetPath}");
        Console.WriteLine($"  APK size:      {sizeMb:F2} MB ({fileInfo.Length:N0} bytes)");

        try
        {
            using ZipArchive archive = ZipFile.OpenRead(targetPath);
            long libSize = 0;
            long assetSize = 0;
            long dexSize = 0;

            foreach (ZipArchiveEntry entry in archive.Entries)
                if (entry.FullName.StartsWith("lib/", StringComparison.OrdinalIgnoreCase))
                    libSize += entry.Length;
                else if (entry.FullName.StartsWith("assets/", StringComparison.OrdinalIgnoreCase))
                    assetSize += entry.Length;
                else if (entry.FullName.EndsWith(".dex", StringComparison.OrdinalIgnoreCase)) dexSize += entry.Length;

            Console.WriteLine($"  Native libs:   {(double)libSize / (1024 * 1024):F2} MB uncompressed");
            Console.WriteLine($"  Game assets:   {(double)assetSize / (1024 * 1024):F2} MB uncompressed");
            Console.WriteLine($"  DEX code:      {(double)dexSize / (1024 * 1024):F2} MB uncompressed");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"  (Could not read internal APK zip details: {ex.Message})");
        }
    }

    protected override void PostVerify(BuildContext context, string targetPath)
    {
        if (!context.Options.InstallOnDevice || _adbExe is null) return;

        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine("\nInstalling APK to connected device via ADB...");
        Console.ResetColor();

        int exitCode = ProcessRunner.RunProcess(_adbExe, ["install", "-r", targetPath], context.OutDir);
        if (exitCode == 0)
            ConsoleLog.Success("Installation completed successfully!");
        else
            ConsoleLog.Warning($"ADB install exited with code {exitCode}.");
    }
}
