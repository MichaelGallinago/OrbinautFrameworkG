using System.Diagnostics;
using BuildTool.Common;

namespace BuildTool.Targets;

public sealed class ReleaseTarget(IReadOnlyList<Func<IBuildTarget>> targetFactories) : IBuildTarget
{
    private const string LogPrefix = "BuildRelease";
    private readonly IReadOnlyList<Func<IBuildTarget>> _targetFactories = targetFactories;

    public string Name => "release";
    public IReadOnlyList<string> Aliases => ["all"];
    public string Description => "Build release packages for all platforms (pipelined)";
    public IReadOnlyList<string> ReleaseArchitectures => [];

    public bool IsSupportedOnCurrentHost(out string? skipReason)
    {
        skipReason = null;
        return true;
    }

    public string GetRelativeOutDirName(string? architecture) => "Release";

    public ExportJobHandle ExecuteExportPhase(BuildOptions options, string repoRoot) =>
        ExportJobHandle.Failed(Execute(options, repoRoot));

    public int Execute(BuildOptions options, string repoRoot)
    {
        IReadOnlyList<ReleaseJobSpec>? jobs = ExpandJobs(options, _targetFactories);
        if (jobs is null) return 1;

        int maxPostJobs = options.MaxPostJobs ?? Math.Clamp(Environment.ProcessorCount / 2, 1, 2);
        PrintReleaseBanner(options, jobs.Count, maxPostJobs);

        if (options is { DryRun: false, SkipAudio: false })
        {
            string projectDir = Path.Combine(repoRoot, "OrbinautFrameworkG");
            int audioExit = AudioCompressor.EnsureCompressed(
                false, repoRoot, projectDir, "[0/N]", LogPrefix);
            if (audioExit != 0) return audioExit;
        }

        var totalStopwatch = Stopwatch.StartNew();
        Dictionary<string, Func<IBuildTarget>> factoryMap = BuildFactoryMap(_targetFactories);
        using var postSemaphore = new SemaphoreSlim(maxPostJobs);
        var immediateResults = new List<ReleaseJobResult>();
        var postTasks = new List<Task<ReleaseJobResult>>();

        RunPipelinedJobs(jobs, factoryMap, options, repoRoot, postSemaphore, immediateResults, postTasks);

        ReleaseJobResult[] completedPost = Task.WhenAll(postTasks).GetAwaiter().GetResult();
        totalStopwatch.Stop();

        var allResults = new List<ReleaseJobResult>(immediateResults.Count + completedPost.Length);
        allResults.AddRange(immediateResults);
        allResults.AddRange(completedPost);

        PrintSummaryTable(allResults, totalStopwatch.Elapsed);
        return allResults.Any(r => r.Status == "FAILED") ? 1 : 0;
    }

    public void PrintHelp()
    {
        Console.WriteLine("Usage: dotnet run --project Utils/BuildTool -- release [options]\n");
        Console.WriteLine("Options:");
        Console.WriteLine("  -AllArchs             Expand every target into all supported release architectures");
        Console.WriteLine("  -Targets <list>       Comma-separated targets (e.g. windows,linux:arm64,web)");
        Console.WriteLine("  -OutDir <path>        Root output directory (each job uses a platform subfolder)");
        Console.WriteLine("  -Godot <path>         Custom path to Godot executable (default: GODOT_EXE or PATH)");
        Console.WriteLine("  -MaxPostJobs <n>      Max concurrent post-processing/archiving tasks (default: 2)");
        Console.WriteLine("  -ContinueOnError      Continue remaining targets if one export fails");
        Console.WriteLine("  -SkipAudio            Skip BGM audio compression");
        Console.WriteLine("  -UseUpx               Enable UPX packing where supported");
        Console.WriteLine("  -SkipArchive          Skip distribution archive creation");
        Console.WriteLine("  -Debug                Export debug builds instead of release");
        Console.WriteLine("  -DryRun               Validate all target configurations without exporting");
        Console.WriteLine("  -Help, -h             Show this help text");
    }

    public static IReadOnlyList<ReleaseJobSpec>? ExpandJobs(
        BuildOptions options,
        IReadOnlyList<Func<IBuildTarget>> targetFactories)
    {
        Dictionary<string, Func<IBuildTarget>> factoryMap = BuildFactoryMap(targetFactories);
        var specs = new List<ReleaseJobSpec>();

        if (string.IsNullOrWhiteSpace(options.TargetsFilter))
        {
            foreach (Func<IBuildTarget> factory in targetFactories)
            {
                IBuildTarget sample = factory();
                AddTargetSpecs(sample, null, options.AllArchitectures, specs);
            }

            return specs;
        }

        string[] entries = options.TargetsFilter.Split(',', StringSplitOptions.TrimEntries);
        foreach (string entry in entries)
        {
            if (string.IsNullOrWhiteSpace(entry))
            {
                ConsoleLog.Error(LogPrefix, "Empty entry in -Targets list.");
                return null;
            }

            if (!TryParseTargetEntry(entry, factoryMap, options.AllArchitectures, specs)) return null;
        }

        return specs;
    }

    private static bool TryParseTargetEntry(
        string entry,
        Dictionary<string, Func<IBuildTarget>> factoryMap,
        bool allArchitectures,
        List<ReleaseJobSpec> specs)
    {
        int colonIndex = entry.IndexOf(':');
        string rawName = colonIndex >= 0 ? entry[..colonIndex].Trim() : entry.Trim();
        string? explicitArch = colonIndex >= 0 ? entry[(colonIndex + 1)..].Trim().ToLowerInvariant() : null;

        if (!factoryMap.TryGetValue(rawName, out Func<IBuildTarget>? factory))
        {
            ConsoleLog.Error(LogPrefix, $"Unknown target '{rawName}' in -Targets.");
            return false;
        }

        if (colonIndex >= 0 && string.IsNullOrWhiteSpace(explicitArch))
        {
            ConsoleLog.Error(LogPrefix, $"Missing architecture after ':' in '{entry}'.");
            return false;
        }

        AddTargetSpecs(factory(), explicitArch, allArchitectures, specs);
        return true;
    }

    private static void AddTargetSpecs(
        IBuildTarget sample,
        string? explicitArch,
        bool allArchitectures,
        List<ReleaseJobSpec> specs)
    {
        if (explicitArch is not null)
        {
            specs.Add(new ReleaseJobSpec(sample.Name, explicitArch, $"{sample.Name}:{explicitArch}"));
            return;
        }

        if (!allArchitectures)
        {
            specs.Add(new ReleaseJobSpec(sample.Name, null, sample.Name));
            return;
        }

        foreach (string arch in sample.ReleaseArchitectures)
        {
            string? jobArch = string.IsNullOrEmpty(arch) ? null : arch;
            string display = jobArch is null ? sample.Name : $"{sample.Name}:{jobArch}";
            specs.Add(new ReleaseJobSpec(sample.Name, jobArch, display));
        }
    }

    private static Dictionary<string, Func<IBuildTarget>> BuildFactoryMap(
        IReadOnlyList<Func<IBuildTarget>> targetFactories)
    {
        var map = new Dictionary<string, Func<IBuildTarget>>(StringComparer.OrdinalIgnoreCase);
        foreach (Func<IBuildTarget> factory in targetFactories)
        {
            IBuildTarget sample = factory();
            map[sample.Name] = factory;
            foreach (string alias in sample.Aliases) map[alias] = factory;
        }

        return map;
    }

    private static void RunPipelinedJobs(
        IReadOnlyList<ReleaseJobSpec> jobs,
        Dictionary<string, Func<IBuildTarget>> factoryMap,
        BuildOptions options,
        string repoRoot,
        SemaphoreSlim postSemaphore,
        List<ReleaseJobResult> immediateResults,
        List<Task<ReleaseJobResult>> postTasks)
    {
        for (var i = 0; i < jobs.Count; i++)
        {
            ReleaseJobSpec spec = jobs[i];
            IBuildTarget target = factoryMap[spec.TargetName]();
            ConsoleLog.Step($"\n[{i + 1}/{jobs.Count}] {spec.DisplayName}");

            if (!options.DryRun && !target.IsSupportedOnCurrentHost(out string? skipReason))
            {
                ConsoleLog.Warning($"Skipping {spec.DisplayName}: {skipReason}");
                immediateResults.Add(new ReleaseJobResult(
                    spec.DisplayName,
                    "SKIPPED",
                    TimeSpan.Zero,
                    TimeSpan.Zero,
                    skipReason ?? "Unsupported on current host"));
                continue;
            }

            string jobOutDir = string.IsNullOrWhiteSpace(options.OutDir)
                ? string.Empty
                : Path.Combine(options.OutDir, target.GetRelativeOutDirName(spec.Architecture));

            BuildOptions jobOptions = options.CloneForJob(spec.Architecture, jobOutDir, true);

            var exportStopwatch = Stopwatch.StartNew();
            ExportJobHandle handle = target.ExecuteExportPhase(jobOptions, repoRoot);
            exportStopwatch.Stop();

            if (handle.ExportExitCode != 0)
            {
                immediateResults.Add(new ReleaseJobResult(
                    spec.DisplayName,
                    "FAILED",
                    exportStopwatch.Elapsed,
                    TimeSpan.Zero,
                    $"Export exited with code {handle.ExportExitCode}"));
                if (!options.ContinueOnError) break;

                continue;
            }

            if (handle.PostProcessAction is null)
            {
                immediateResults.Add(new ReleaseJobResult(
                    spec.DisplayName,
                    options.DryRun ? "DRY-RUN" : "OK",
                    exportStopwatch.Elapsed,
                    TimeSpan.Zero,
                    handle.OutDir));
                continue;
            }

            TimeSpan exportElapsed = exportStopwatch.Elapsed;
            postTasks.Add(RunPostProcessAsync(spec.DisplayName, handle, exportElapsed, postSemaphore));
        }
    }

    private static async Task<ReleaseJobResult> RunPostProcessAsync(
        string displayName,
        ExportJobHandle handle,
        TimeSpan exportElapsed,
        SemaphoreSlim postSemaphore)
    {
        await postSemaphore.WaitAsync().ConfigureAwait(false);
        var postStopwatch = Stopwatch.StartNew();
        try
        {
            int exitCode = await Task.Run(handle.PostProcessAction!).ConfigureAwait(false);
            postStopwatch.Stop();
            return exitCode == 0
                ? new ReleaseJobResult(
                    displayName,
                    "OK",
                    exportElapsed,
                    postStopwatch.Elapsed,
                    handle.OutDir)
                : new ReleaseJobResult(
                    displayName,
                    "FAILED",
                    exportElapsed,
                    postStopwatch.Elapsed,
                    $"Post-process exited with code {exitCode}");
        }
        finally
        {
            postSemaphore.Release();
        }
    }

    private static void PrintReleaseBanner(BuildOptions options, int jobCount, int maxPostJobs)
    {
        ConsoleLog.Banner("Building unified release matrix for OrbinautFrameworkG",
        [
            ("Jobs:", jobCount.ToString()),
            ("AllArchs:", options.AllArchitectures.ToString()),
            ("Mode:", options.DebugMode ? "Debug" : "Release"),
            ("PostJobs:", maxPostJobs.ToString()),
            ("Continue:", options.ContinueOnError.ToString()),
            ("DryRun:", options.DryRun.ToString())
        ]);
    }

    private static void PrintSummaryTable(IReadOnlyList<ReleaseJobResult> results, TimeSpan totalElapsed)
    {
        Console.WriteLine("\n=== Release Build Summary ===");
        Console.WriteLine($"{"Target",-20} {"Status",-10} {"Export",8} {"Post",8} {"Total",8}  Output / Reason");
        Console.WriteLine(new string('-', 96));

        foreach (ReleaseJobResult result in results)
        {
            TimeSpan total = result.ExportDuration + result.PostDuration;
            Console.WriteLine(
                $"{result.DisplayName,-20} {result.Status,-10} " +
                $"{result.ExportDuration.TotalSeconds,7:F1}s {result.PostDuration.TotalSeconds,7:F1}s " +
                $"{total.TotalSeconds,7:F1}s  {result.OutputOrReason}");
        }

        Console.WriteLine(new string('-', 96));
        int okCount = results.Count(r => r.Status is "OK" or "DRY-RUN");
        int skipCount = results.Count(r => r.Status == "SKIPPED");
        int failCount = results.Count(r => r.Status == "FAILED");
        Console.WriteLine($"Completed in {totalElapsed.TotalSeconds:F1}s: " +
                          $"{okCount} succeeded, {skipCount} skipped, {failCount} failed.");
    }
}
