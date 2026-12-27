using BuildTool.Common;

namespace BuildTool.Targets;

public sealed class LinuxTarget : GodotExportTarget
{
    public override string Name => "linux";
    public override string Description => "Export Linux build";
    public override IReadOnlyList<string> ReleaseArchitectures => ["x86_64", "arm64", "arm32"];
    protected override string PresetName => "Linux";
    protected override string LogPrefix => "BuildLinux";
    protected override bool UsesUpx => true;
    protected override string AudioStepLabel => "[1/4]";
    protected override string ExportStepLabel => "[2/4]";
    protected override string VerifyStepLabel => "[4/4]";

    public override string GetRelativeOutDirName(string? architecture) =>
        architecture switch
        {
            "arm32" => "Linux-arm32",
            "arm64" => "Linux-arm64",
            _ => "Linux"
        };

    public override void PrintHelp()
    {
        Console.WriteLine("Usage: dotnet run --project Utils/BuildTool -- linux [options]\n");
        Console.WriteLine("Options:");
        Console.WriteLine(
            "  -OutDir <path>      Destination directory for build (default: Build/Linux, Linux-arm64, or Linux-arm32)");
        Console.WriteLine("  -Godot <path>       Custom path to Godot executable (default: GODOT_EXE or PATH)");
        Console.WriteLine(
            "  -Arch <x86_64|arm64|arm32> Target Linux architecture (default: x86_64; arm32 disables Steam)");
        Console.WriteLine("  -Upx <path>         Custom path to upx executable (default: UPX_EXE or PATH)");
        Console.WriteLine("  -SkipAudio          Skip BGM audio compression to OGG");
        Console.WriteLine("  -UseUpx             Enable UPX packing (disabled by default)");
        Console.WriteLine("  -SkipUpx            Skip UPX packing (default)");
        Console.WriteLine("  -Debug              Export debug build instead of release");
        Console.WriteLine("  -DryRun             Validate paths and configuration without exporting");
        Console.WriteLine("  -ArchiveTarGz       Create .tar.gz distribution archive in OutDir (default)");
        Console.WriteLine("  -Archive7z, -7z     Create 7-Zip distribution archive in OutDir");
        Console.WriteLine("  -SkipArchive        Skip distribution archive creation");
        Console.WriteLine("  -Skip7z             Skip 7-Zip distribution archive creation");
        Console.WriteLine("  -SevenZip <path>    Custom path to 7z executable");
        Console.WriteLine("  -Help, -h           Show this help text");
    }

    protected override bool ValidateAndConfigure(BuildOptions options)
    {
        string arch = string.IsNullOrWhiteSpace(options.Architecture) ? "x86_64" : options.Architecture;
        if (arch == "arm") arch = "arm32";

        if (arch is "x86_32" or "x86")
        {
            ConsoleLog.Error(
                LogPrefix,
                $"Unsupported architecture '{arch}'. .NET 10 does not support 32-bit x86 Linux (linux-x86). " +
                $"Expected x86_64, arm64, or arm32.");
            return false;
        }

        if (arch is not ("x86_64" or "arm64" or "arm32"))
        {
            ConsoleLog.Error(
                LogPrefix, $"Unsupported architecture '{arch}'. Expected x86_64, arm64, or arm32.");
            return false;
        }

        options.Architecture = arch;
        options.SkipUpx ??= true;
        options.ArchiveTarGz ??= !options.SkipAllArchives;
        options.Archive7Z ??= false;
        return true;
    }

    protected override string GetTargetOutputPath(BuildContext context) =>
        Path.Combine(context.OutDir, $"OrbinautFrameworkG.{context.Options.Architecture}");

    protected override void PrintBanner(BuildContext context)
    {
        string arch = context.Options.Architecture!;
        string upxStatus = context.Options.SkipUpx == true
            ? "(disabled)"
            : context.UpxExe ?? "(disabled/not found)";

        ConsoleLog.Banner("Building size-optimised Linux release of OrbinautFrameworkG",
        [
            ("Target:", context.OutDir),
            ("Arch:", arch),
            ("Mode:", context.Options.DebugMode ? "Debug" : "Release"),
            ("Steam:", arch == "arm32" ? "disabled (linux-arm)" : "enabled"),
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
        DeploySteamPrerequisites(context.RepoRoot, context.OutDir, arch);

        string dataDir = Path.Combine(context.OutDir, $"data_OrbinautFrameworkG_linuxbsd_{arch}");
        string nativeAotSo = Path.Combine(dataDir, "OrbinautFrameworkG.so");

        UpxPacker.Pack(
            context.UpxExe,
            context.Options.SkipUpx == true,
            context.OutDir,
            "[3/4]",
            [
                new UpxPacker.UpxTarget(Path.GetFileName(targetPath), targetPath),
                new UpxPacker.UpxTarget("NativeAOT OrbinautFrameworkG.so", nativeAotSo)
            ]);
        return 0;
    }

    protected override void CreateArchives(BuildContext context)
    {
        if (context.Options.ArchiveTarGz == true) ArchivePacker.CreateTarGz(context.OutDir);

        if (context.Options.Archive7Z == true) ArchivePacker.Create7Z(context.OutDir, context.Options.SevenZipPath);
    }

    private static void DeploySteamPrerequisites(string repoRoot, string outDir, string architecture)
    {
        string rootSo = Path.Combine(outDir, "libsteam_api.so");
        if (architecture == "arm32")
        {
            if (File.Exists(rootSo)) File.Delete(rootSo);
        }
        else
        {
            string nativeRid = architecture == "arm64" ? "linux-arm64" : "linux-x64";
            string steamSoSource =
                Path.Combine(repoRoot, "ThirdParty", "Steamworks", "native", nativeRid, "libsteam_api.so");
            if (File.Exists(steamSoSource)) File.Copy(steamSoSource, rootSo, true);
        }

        string dataDir = Path.Combine(outDir, $"data_OrbinautFrameworkG_linuxbsd_{architecture}");
        if (!Directory.Exists(dataDir)) return;

        string redundantSo = Path.Combine(dataDir, "libsteam_api.so");
        if (File.Exists(redundantSo)) File.Delete(redundantSo);
    }
}
