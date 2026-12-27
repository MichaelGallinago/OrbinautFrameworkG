using System.IO.Compression;
using BuildTool.Common;

namespace BuildTool.Targets;

public sealed class MacOsTarget : GodotExportTarget
{
    public override string Name => "macos";
    public override IReadOnlyList<string> Aliases => ["mac", "osx"];
    public override string Description => "Export macOS build";
    public override IReadOnlyList<string> ReleaseArchitectures => ["universal"];
    protected override string PresetName => "macOS";
    protected override string LogPrefix => "BuildMacOS";

    public override string GetRelativeOutDirName(string? architecture) =>
        architecture switch
        {
            "arm64" => "macOS-arm64",
            "x86_64" => "macOS-x86_64",
            _ => "macOS"
        };

    public override void PrintHelp()
    {
        Console.WriteLine("Usage: dotnet run --project Utils/BuildTool -- macos [options]\n");
        Console.WriteLine("Options:");
        Console.WriteLine("  -OutDir <path>               Destination directory for build (default: Build/macOS)");
        Console.WriteLine(
            "  -Godot <path>                Custom path to Godot executable (default: GODOT_EXE or PATH)");
        Console.WriteLine("  -Arch <universal|arm64|x86_64> Target macOS architecture (default: universal)");
        Console.WriteLine("  -Format <app|zip|dmg>        Output bundle format (default: app on macOS, zip otherwise)");
        Console.WriteLine("  -SkipAudio                   Skip BGM audio compression to OGG");
        Console.WriteLine("  -Debug                       Export debug build instead of release");
        Console.WriteLine("  -DryRun                      Validate paths and configuration without exporting");
        Console.WriteLine("  -Archive7z, -7z              Create 7-Zip distribution archive in OutDir (default)");
        Console.WriteLine("  -SkipArchive, -Skip7z        Skip 7-Zip distribution archive creation");
        Console.WriteLine("  -SevenZip <path>             Custom path to 7z executable");
        Console.WriteLine("  -Help, -h                    Show this help text");
    }

    protected override bool ValidateAndConfigure(BuildOptions options)
    {
        string arch = string.IsNullOrWhiteSpace(options.Architecture) ? "universal" : options.Architecture;
        if (arch is not ("universal" or "arm64" or "x86_64"))
        {
            ConsoleLog.Error(
                LogPrefix, $"Unsupported architecture '{arch}'. Expected universal, arm64, or x86_64.");
            return false;
        }

        string format = string.IsNullOrWhiteSpace(options.Format)
            ? OperatingSystem.IsMacOS() ? "app" : "zip"
            : options.Format;
        if (format is not ("app" or "zip" or "dmg"))
        {
            ConsoleLog.Error(LogPrefix, $"Unsupported format '{format}'. Expected app, zip, or dmg.");
            return false;
        }

        options.Architecture = arch;
        options.Format = format;
        options.Archive7Z ??= !options.SkipAllArchives;
        return true;
    }

    protected override string GetTargetOutputPath(BuildContext context) =>
        Path.Combine(context.OutDir, $"OrbinautFrameworkG.{context.Options.Format}");

    protected override void PrintBanner(BuildContext context)
    {
        ConsoleLog.Banner("Building size-optimised macOS release of OrbinautFrameworkG",
        [
            ("Target:", context.OutDir),
            ("Arch:", context.Options.Architecture!),
            ("Format:", context.Options.Format!),
            ("Mode:", context.Options.DebugMode ? "Debug" : "Release"),
            ("Godot:", context.GodotExe!)
        ]);
    }

    protected override IReadOnlyDictionary<string, string> GetPresetOptionOverrides(BuildContext context) =>
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["binary_format/architecture"] = $"\"{context.Options.Architecture}\""
        };

    protected override bool OutputExists(BuildContext context, string targetPath) =>
        context.Options.Format == "app" ? Directory.Exists(targetPath) : File.Exists(targetPath);

    protected override int PostExport(BuildContext context, string targetPath)
    {
        DeploySteamPrerequisites(context.RepoRoot, context.Options.Format!, targetPath);
        return 0;
    }

    protected override void PrintVerification(BuildContext context, string targetPath) =>
        BuildSummaryPrinter.Print(context.OutDir, VerifyStepLabel, 30);

    protected override void CreateArchives(BuildContext context)
    {
        if (context.Options.Archive7Z == true) ArchivePacker.Create7Z(context.OutDir, context.Options.SevenZipPath);
    }

    private static void DeploySteamPrerequisites(string repoRoot, string format, string targetPath)
    {
        string steamDylibSource =
            Path.Combine(repoRoot, "ThirdParty", "Steamworks", "native", "osx", "libsteam_api.dylib");
        if (!File.Exists(steamDylibSource)) return;

        switch (format)
        {
            case "app" when Directory.Exists(targetPath):
            {
                string frameworksDir = Path.Combine(targetPath, "Contents", "Frameworks");
                Directory.CreateDirectory(frameworksDir);
                File.Copy(steamDylibSource, Path.Combine(frameworksDir, "libsteam_api.dylib"), true);

                string resourcesDir = Path.Combine(targetPath, "Contents", "Resources");
                if (!Directory.Exists(resourcesDir)) return;

                foreach (string redundant in Directory.GetFiles(resourcesDir, "libsteam_api.dylib",
                             SearchOption.AllDirectories)) File.Delete(redundant);

                return;
            }
            case "zip" when File.Exists(targetPath):
                InjectSteamDylibIntoZip(targetPath, steamDylibSource);
                break;
        }
    }

    private static void InjectSteamDylibIntoZip(string zipPath, string steamDylibSource)
    {
        using ZipArchive archive = ZipFile.Open(zipPath, ZipArchiveMode.Update);
        string? appRoot = null;
        var toDelete = new List<ZipArchiveEntry>();

        foreach (ZipArchiveEntry entry in archive.Entries)
        {
            if (appRoot is null)
            {
                int appIndex = entry.FullName.IndexOf(".app/", StringComparison.OrdinalIgnoreCase);
                if (appIndex >= 0) appRoot = entry.FullName[..(appIndex + 5)];
            }

            if (entry.FullName.EndsWith("/libsteam_api.dylib", StringComparison.OrdinalIgnoreCase)) toDelete.Add(entry);
        }

        foreach (ZipArchiveEntry entry in toDelete) entry.Delete();

        string entryPath = (appRoot ?? "OrbinautFrameworkG.app/") + "Contents/Frameworks/libsteam_api.dylib";
        archive.CreateEntryFromFile(steamDylibSource, entryPath, CompressionLevel.Optimal);
    }
}
