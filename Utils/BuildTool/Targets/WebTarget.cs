using BuildTool.Common;

namespace BuildTool.Targets;

public sealed class WebTarget : IBuildTarget
{
    private const string LogPrefix = "BuildWeb";

    public string Name => "web";
    public IReadOnlyList<string> Aliases => ["wasm", "html5"];
    public string Description => "Publish WebAssembly (HTML5) build";
    public IReadOnlyList<string> ReleaseArchitectures => [string.Empty];

    public bool IsSupportedOnCurrentHost(out string? skipReason)
    {
        skipReason = null;
        return true;
    }

    public string GetRelativeOutDirName(string? architecture) => "Web";

    public int Execute(BuildOptions options, string repoRoot)
    {
        ExportJobHandle handle = ExecuteExportPhase(options, repoRoot);
        if (handle.ExportExitCode != 0) return handle.ExportExitCode;

        return handle.PostProcessAction?.Invoke() ?? 0;
    }

    public ExportJobHandle ExecuteExportPhase(BuildOptions options, string repoRoot)
    {
        string webProject = Path.Combine(repoRoot, "OrbinautFrameworkG.web", "OrbinautFrameworkG.web.csproj");
        if (!File.Exists(webProject))
        {
            ConsoleLog.Error(LogPrefix, $"Web host project not found: {webProject}");
            return ExportJobHandle.Failed(1);
        }

        string appBundleDir = Path.Combine(repoRoot, "OrbinautFrameworkG.web", "AppBundle");
        string outDir = !string.IsNullOrWhiteSpace(options.OutDir)
            ? Path.GetFullPath(options.OutDir)
            : appBundleDir;

        string configuration = options.DebugMode ? "Debug" : "Release";

        ConsoleLog.Banner("Publishing WebAssembly build of OrbinautFrameworkG",
        [
            ("Project:", webProject),
            ("Target:", outDir),
            ("Mode:", configuration)
        ]);

        if (options.DryRun)
        {
            Console.WriteLine("\n[DryRun] Configuration verified successfully. No publish performed.");
            return ExportJobHandle.DryRun(outDir);
        }

        ConsoleLog.Step("\n[1/2] Publishing OrbinautFrameworkG.web...");
        List<string> publishArgs = ["publish", webProject, "-c", configuration];
        if (options.SkipAudio) publishArgs.Add("-p:SkipAudioCompression=true");

        int publishExit = ProcessRunner.RunProcess("dotnet", publishArgs, repoRoot);
        if (publishExit != 0 || !Directory.Exists(appBundleDir))
        {
            ConsoleLog.Error(LogPrefix, $"Web publish failed with exit code {publishExit}.");
            return ExportJobHandle.Failed(publishExit != 0 ? publishExit : 1);
        }

        return new ExportJobHandle(
            0, outDir, appBundleDir, () => RunPostPhase(appBundleDir, outDir, options));
    }

    public void PrintHelp()
    {
        Console.WriteLine("Usage: dotnet run --project Utils/BuildTool -- web [options]\n");
        Console.WriteLine("Options:");
        Console.WriteLine("  -OutDir <path>        Destination directory (default: OrbinautFrameworkG.web/AppBundle)");
        Console.WriteLine("  -SkipAudio            Skip BGM audio compression to OGG");
        Console.WriteLine("  -Debug                Publish Debug configuration instead of Release");
        Console.WriteLine("  -DryRun               Validate paths and configuration without publishing");
        Console.WriteLine("  -Archive7z, -7z       Create 7-Zip distribution archive in OutDir");
        Console.WriteLine("  -SevenZip <path>      Custom path to 7z executable");
        Console.WriteLine("  -Help, -h             Show this help text");
    }

    private static int RunPostPhase(string appBundleDir, string outDir, BuildOptions options)
    {
        if (!string.Equals(outDir, appBundleDir, StringComparison.OrdinalIgnoreCase))
            CopyDirectory(appBundleDir, outDir);

        BuildSummaryPrinter.Print(outDir, "[2/2]", 30);

        if (options.Archive7Z == true) ArchivePacker.Create7Z(outDir, options.SevenZipPath);

        ConsoleLog.Success("\nweb build finished successfully!");
        return 0;
    }

    private static void CopyDirectory(string sourceDir, string targetDir)
    {
        var stack = new Stack<(string Source, string Target)>();
        stack.Push((sourceDir, targetDir));

        while (stack.Count > 0)
        {
            (string currentSource, string currentTarget) = stack.Pop();
            Directory.CreateDirectory(currentTarget);

            foreach (string file in Directory.GetFiles(currentSource))
                File.Copy(file, Path.Combine(currentTarget, Path.GetFileName(file)), true);

            foreach (string subDir in Directory.GetDirectories(currentSource))
                stack.Push((subDir, Path.Combine(currentTarget, Path.GetFileName(subDir))));
        }
    }
}
