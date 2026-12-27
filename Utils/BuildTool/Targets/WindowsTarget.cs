using BuildTool.Common;

namespace BuildTool.Targets;

public sealed class WindowsTarget : GodotExportTarget
{
    public override string Name => "windows";
    public override IReadOnlyList<string> Aliases => ["win"];
    public override string Description => "Export Windows Desktop build";
    public override IReadOnlyList<string> ReleaseArchitectures => ["x86_64", "x86_32", "arm64"];
    protected override string PresetName => "Windows Desktop";
    protected override string LogPrefix => "BuildWindows";
    protected override bool UsesUpx => true;
    protected override string AudioStepLabel => "[1/4]";
    protected override string ExportStepLabel => "[2/4]";
    protected override string VerifyStepLabel => "[4/4]";

    public override string GetRelativeOutDirName(string? architecture) =>
        architecture switch
        {
            "x86_32" => "Windows-x86_32",
            "arm64" => "Windows-arm64",
            _ => "Windows"
        };

    public override void PrintHelp()
    {
        Console.WriteLine("Usage: dotnet run --project Utils/BuildTool -- windows [options]\n");
        Console.WriteLine("Options:");
        Console.WriteLine(
            "  -OutDir <path>        Destination directory (default: Build/Windows, Windows-x86_32, or Windows-arm64)");
        Console.WriteLine(
            "  -Arch <x86_64|x86_32|arm64> Target Windows architecture (default: x86_64; x86_32/arm64 disable Steam)");
        Console.WriteLine("  -Godot <path>         Custom path to godot executable (default: GODOT_EXE or PATH)");
        Console.WriteLine("  -Upx <path>           Custom path to upx.exe (default: UPX_EXE or PATH)");
        Console.WriteLine("  -SkipAudio            Skip BGM audio compression to OGG");
        Console.WriteLine("  -UseUpx               Enable UPX packing (disabled by default)");
        Console.WriteLine("  -SkipUpx              Skip UPX packing (default)");
        Console.WriteLine("  -Debug                Export debug build instead of release");
        Console.WriteLine("  -DryRun               Validate paths and configuration without exporting");
        Console.WriteLine("  -Archive7z, -7z       Create 7-Zip distribution archive in OutDir (default)");
        Console.WriteLine("  -SkipArchive, -Skip7z Skip 7-Zip distribution archive creation");
        Console.WriteLine(
            "  -SevenZip <path>      Custom path to 7z.exe (default: SEVEN_ZIP_EXE, PATH, Scoop, or Program Files)");
        Console.WriteLine("  -Help, -h             Show this help text");
    }

    protected override bool ValidateAndConfigure(BuildOptions options)
    {
        string arch = string.IsNullOrWhiteSpace(options.Architecture) ? "x86_64" : options.Architecture;
        if (arch == "x86") arch = "x86_32";

        if (arch is not ("x86_64" or "x86_32" or "arm64"))
        {
            ConsoleLog.Error(
                LogPrefix, $"Unsupported architecture '{arch}'. Expected x86_64, x86_32, or arm64.");
            return false;
        }

        options.Architecture = arch;
        options.SkipUpx ??= true;
        options.Archive7Z ??= !options.SkipAllArchives;
        return true;
    }

    protected override string GetTargetOutputPath(BuildContext context) =>
        Path.Combine(context.OutDir, "OrbinautFrameworkG.exe");

    protected override void PrintBanner(BuildContext context)
    {
        string arch = context.Options.Architecture!;
        string steamStatus = arch switch
        {
            "x86_32" => "disabled (win-x86)",
            "arm64" => "disabled (win-arm64)",
            _ => "enabled"
        };
        string upxStatus = context.Options.SkipUpx == true
            ? "(disabled)"
            : context.UpxExe ?? "(disabled/not found)";

        ConsoleLog.Banner("Building size-optimised Windows release of OrbinautFrameworkG",
        [
            ("Target:", context.OutDir),
            ("Arch:", arch),
            ("Mode:", context.Options.DebugMode ? "Debug" : "Release"),
            ("Steam:", steamStatus),
            ("Godot:", context.GodotExe!),
            ("UPX:", upxStatus)
        ]);
    }

    protected override IReadOnlyDictionary<string, string> GetPresetOptionOverrides(BuildContext context) =>
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["binary_format/architecture"] = $"\"{context.Options.Architecture}\""
        };

    protected override int PostExport(BuildContext context, string targetPath)
    {
        string arch = context.Options.Architecture!;
        DeploySteamPrerequisites(context.RepoRoot, context.ProjectDir, context.OutDir, arch);

        if (arch == "arm64")
        {
            Console.WriteLine("\n[3/4] UPX compression skipped (unsupported for Windows ARM64).");
            return 0;
        }

        string targetDll = Path.Combine(
            context.OutDir,
            $"data_OrbinautFrameworkG_windows_{arch}",
            "OrbinautFrameworkG.dll");

        UpxPacker.Pack(
            context.UpxExe,
            context.Options.SkipUpx == true,
            context.OutDir,
            "[3/4]",
            [
                new UpxPacker.UpxTarget("OrbinautFrameworkG.exe (--compress-icons=0)", targetPath,
                    "--compress-icons=0"),
                new UpxPacker.UpxTarget("NativeAOT OrbinautFrameworkG.dll", targetDll)
            ]);
        return 0;
    }

    protected override void CreateArchives(BuildContext context)
    {
        if (context.Options.Archive7Z == true) ArchivePacker.Create7Z(context.OutDir, context.Options.SevenZipPath);
    }

    private static void DeploySteamPrerequisites(string repoRoot, string projectDir, string outDir, string architecture)
    {
        string rootDll = Path.Combine(outDir, "steam_api64.dll");
        if (architecture == "x86_64")
        {
            string vendoredDll =
                Path.Combine(repoRoot, "ThirdParty", "Steamworks", "native", "win-x64", "steam_api64.dll");
            string legacyDll = Path.Combine(projectDir, "steam_api64.dll");
            string steamDllSource = File.Exists(vendoredDll) ? vendoredDll : legacyDll;
            if (File.Exists(steamDllSource)) File.Copy(steamDllSource, rootDll, true);
        }
        else if (File.Exists(rootDll))
        {
            File.Delete(rootDll);
        }

        string dataDir = Path.Combine(outDir, $"data_OrbinautFrameworkG_windows_{architecture}");
        if (!Directory.Exists(dataDir)) return;

        string redundantDll = Path.Combine(dataDir, "steam_api64.dll");
        if (File.Exists(redundantDll)) File.Delete(redundantDll);
    }
}
