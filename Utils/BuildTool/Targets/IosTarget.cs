using BuildTool.Common;

namespace BuildTool.Targets;

public sealed class IosTarget : GodotExportTarget
{
    private string? _xcodePath;

    public override string Name => "ios";
    public override string Description => "Export iOS Xcode project / IPA build";
    public override IReadOnlyList<string> ReleaseArchitectures => ["arm64"];
    protected override string PresetName => "iOS";
    protected override string LogPrefix => "BuildIOS";

    public override bool IsSupportedOnCurrentHost(out string? skipReason)
    {
        if (OperatingSystem.IsMacOS())
        {
            skipReason = null;
            return true;
        }

        skipReason = "Requires macOS with Xcode";
        return false;
    }

    public override string GetRelativeOutDirName(string? architecture) => "iOS";

    public override void PrintHelp()
    {
        Console.WriteLine("Usage: dotnet run --project Utils/BuildTool -- ios [options]\n");
        Console.WriteLine("Options:");
        Console.WriteLine("  -OutDir <path>      Destination directory for build (default: Build/iOS)");
        Console.WriteLine("  -Godot <path>       Custom path to Godot executable (default: GODOT_EXE or PATH)");
        Console.WriteLine("  -BundleId <id>      Override iOS bundle identifier in export_presets.cfg");
        Console.WriteLine("  -TeamId <id>        Override Apple Team ID in export_presets.cfg");
        Console.WriteLine("  -Simulator          Target iOS Simulator when building Xcode project");
        Console.WriteLine("  -BuildIpa           Run xcodebuild after exporting the Xcode project");
        Console.WriteLine("  -SkipAudio          Skip BGM audio compression to OGG");
        Console.WriteLine("  -Debug              Export debug build instead of release");
        Console.WriteLine("  -DryRun             Validate paths and configuration without exporting");
        Console.WriteLine("  -Help, -h           Show this help text");
    }

    protected override bool ValidateAndConfigure(BuildOptions options) => true;

    protected override string GetTargetOutputPath(BuildContext context) =>
        Path.Combine(context.OutDir, "OrbinautFrameworkG.xcodeproj");

    protected override bool Preflight(BuildContext context, out int exitCode)
    {
        string presetsPath = Path.Combine(context.ProjectDir, "export_presets.cfg");
        if (!File.Exists(presetsPath) ||
            !ExportPresetsFile.HasPlatform(File.ReadAllText(presetsPath), "iOS"))
        {
            ConsoleLog.Error(LogPrefix, "iOS export preset not found in OrbinautFrameworkG/export_presets.cfg.");
            exitCode = 1;
            return false;
        }

        if (!OperatingSystem.IsMacOS())
        {
            _xcodePath = null;
            exitCode = 0;
            return true;
        }

        _xcodePath = ProcessRunner.RunProcessCaptureStdout("xcrun", ["xcode-select", "-p"], out string stdout)
            ? stdout
            : null;
        if (_xcodePath is null && !context.Options.DryRun)
        {
            ConsoleLog.Error(LogPrefix,
                "Xcode command line tools not found. Install Xcode and run 'xcode-select --switch'.");
            exitCode = 1;
            return false;
        }

        exitCode = 0;
        return true;
    }

    protected override void PrintBanner(BuildContext context)
    {
        ConsoleLog.Banner("Building size-optimised iOS build of OrbinautFrameworkG",
        [
            ("Target:", context.OutDir),
            ("Mode:", context.Options.DebugMode ? "Debug" : "Release"),
            ("Arch:", context.Options.Simulator ? "ios-arm64 (Simulator)" : "ios-arm64 (Device)"),
            ("BuildIPA:", context.Options.BuildIpa.ToString()),
            ("Godot:", context.GodotExe!),
            ("Xcode:", _xcodePath ?? "(not available on this OS)")
        ]);
    }

    protected override int HandleDryRun(BuildContext context)
    {
        if (OperatingSystem.IsMacOS()) return base.HandleDryRun(context);

        Console.WriteLine(
            "\n[DryRun] Notice: iOS NativeAOT and Xcode export require a macOS host with Xcode installed.");
        Console.WriteLine("[DryRun] Local repository, Godot binary, and iOS preset verified.");
        return 0;
    }

    protected override bool PrepareForExport(BuildContext context, out int exitCode)
    {
        if (OperatingSystem.IsMacOS())
        {
            exitCode = 0;
            return true;
        }

        const string message =
            "iOS export requires macOS with Xcode installed (NativeAOT for ios-arm64 and xcodebuild are macOS-only).";
        ConsoleLog.Error(LogPrefix, message);
        exitCode = 1;
        return false;
    }

    protected override IReadOnlyDictionary<string, string> GetPresetOptionOverrides(BuildContext context)
    {
        var overrides = new Dictionary<string, string>(StringComparer.Ordinal);
        if (!string.IsNullOrWhiteSpace(context.Options.BundleId))
            overrides["application/bundle_identifier"] = $"\"{context.Options.BundleId}\"";

        if (!string.IsNullOrWhiteSpace(context.Options.TeamId))
            overrides["application/app_store_team_id"] = $"\"{context.Options.TeamId}\"";

        return overrides;
    }

    protected override int PostExport(BuildContext context, string targetPath)
    {
        if (!context.Options.BuildIpa) return 0;

        ConsoleLog.Step("\nBuilding Xcode project...");
        string sdk = context.Options.Simulator ? "iphonesimulator" : "iphoneos";
        string configuration = context.Options.DebugMode ? "Debug" : "Release";
        string archivePath = Path.Combine(context.OutDir, "OrbinautFrameworkG.xcarchive");

        string[] args = context.Options.Simulator
            ?
            [
                "-project", targetPath, "-scheme", "OrbinautFrameworkG", "-configuration", configuration, "-sdk", sdk,
                "build"
            ]
            :
            [
                "-project", targetPath, "-scheme", "OrbinautFrameworkG", "-configuration", configuration, "-sdk", sdk,
                "-archivePath", archivePath, "archive"
            ];

        int exitCode = ProcessRunner.RunProcess("xcodebuild", args, context.OutDir);
        if (exitCode != 0) ConsoleLog.Error(LogPrefix, $"xcodebuild failed with exit code {exitCode}.");

        return exitCode;
    }

    protected override void PrintVerification(BuildContext context, string targetPath) =>
        BuildSummaryPrinter.Print(context.OutDir, VerifyStepLabel, 30);
}
