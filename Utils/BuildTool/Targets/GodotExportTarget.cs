using BuildTool.Common;

namespace BuildTool.Targets;

public abstract class GodotExportTarget : IBuildTarget
{
    protected abstract string PresetName { get; }
    protected abstract string LogPrefix { get; }

    protected virtual bool UsesUpx => false;
    protected virtual string AudioStepLabel => "[1/3]";
    protected virtual string ExportStepLabel => "[2/3]";
    protected virtual string VerifyStepLabel => "[3/3]";

    public abstract string Name { get; }
    public virtual IReadOnlyList<string> Aliases => [];
    public abstract string Description { get; }
    public abstract IReadOnlyList<string> ReleaseArchitectures { get; }

    public virtual bool IsSupportedOnCurrentHost(out string? skipReason)
    {
        skipReason = null;
        return true;
    }

    public abstract string GetRelativeOutDirName(string? architecture);

    public int Execute(BuildOptions options, string repoRoot)
    {
        ExportJobHandle handle = ExecuteExportPhase(options, repoRoot);
        if (handle.ExportExitCode != 0) return handle.ExportExitCode;

        return handle.PostProcessAction?.Invoke() ?? 0;
    }

    public ExportJobHandle ExecuteExportPhase(BuildOptions options, string repoRoot)
    {
        if (!ValidateAndConfigure(options)) return ExportJobHandle.Failed(1);

        string projectDir = Path.Combine(repoRoot, "OrbinautFrameworkG");
        string outDir = !string.IsNullOrWhiteSpace(options.OutDir)
            ? Path.GetFullPath(options.OutDir)
            : Path.Combine(repoRoot, "Build", GetRelativeOutDirName(options.Architecture));

        string godotVersion = RepositoryPaths.ReadGodotVersion(repoRoot);
        string? godotExe = ToolResolver.ResolveGodotExecutable(options.GodotPath, godotVersion);
        if (godotExe is null)
        {
            ConsoleLog.Error(LogPrefix, "Godot editor executable not found. Specify via -Godot or set GODOT_EXE.");
            return ExportJobHandle.Failed(1);
        }

        string? upxExe = UsesUpx ? ToolResolver.ResolveUpx(options.UpxPath) : null;
        var context = new BuildContext(repoRoot, projectDir, outDir, godotVersion, godotExe, upxExe, options);

        if (!Preflight(context, out int preflightExit)) return ExportJobHandle.Failed(preflightExit);

        PrintBanner(context);

        if (options.DryRun)
        {
            int dryExit = HandleDryRun(context);
            return dryExit == 0 ? ExportJobHandle.DryRun(outDir) : ExportJobHandle.Failed(dryExit);
        }

        if (!PrepareForExport(context, out int prepareExit)) return ExportJobHandle.Failed(prepareExit);

        int audioExit = AudioCompressor.EnsureCompressed(
            options.SkipAudio,
            repoRoot,
            projectDir,
            AudioStepLabel,
            LogPrefix);
        if (audioExit != 0) return ExportJobHandle.Failed(audioExit);

        string targetPath = GetTargetOutputPath(context);
        int exportExit = RunExportWithPresetScope(context, targetPath);
        if (exportExit != 0) return ExportJobHandle.Failed(exportExit);

        return new ExportJobHandle(0, outDir, targetPath, () => RunPostPhase(context, targetPath));
    }

    public abstract void PrintHelp();

    protected abstract bool ValidateAndConfigure(BuildOptions options);
    protected abstract string GetTargetOutputPath(BuildContext context);
    protected abstract void PrintBanner(BuildContext context);

    protected virtual bool Preflight(BuildContext context, out int exitCode)
    {
        exitCode = 0;
        return true;
    }

    protected virtual int HandleDryRun(BuildContext context)
    {
        Console.WriteLine("\n[DryRun] Configuration verified successfully. No export performed.");
        return 0;
    }

    protected virtual bool PrepareForExport(BuildContext context, out int exitCode)
    {
        exitCode = 0;
        return true;
    }

    protected virtual IReadOnlyDictionary<string, string> GetPresetOptionOverrides(BuildContext context) =>
        new Dictionary<string, string>(StringComparer.Ordinal);

    protected virtual IReadOnlyDictionary<string, string>? GetExportEnvironmentOverrides(BuildContext context) => null;

    protected virtual bool OutputExists(BuildContext context, string targetPath) =>
        File.Exists(targetPath) || Directory.Exists(targetPath);

    protected virtual int PostExport(BuildContext context, string targetPath) => 0;

    protected virtual void PrintVerification(BuildContext context, string targetPath) =>
        BuildSummaryPrinter.Print(context.OutDir, VerifyStepLabel);

    protected virtual void CreateArchives(BuildContext context)
    {
    }

    protected virtual void PostVerify(BuildContext context, string targetPath)
    {
    }

    private int RunPostPhase(BuildContext context, string targetPath)
    {
        int postExit = PostExport(context, targetPath);
        if (postExit != 0) return postExit;

        PrintVerification(context, targetPath);
        CreateArchives(context);
        PostVerify(context, targetPath);

        ConsoleLog.Success($"\n{Name} build finished successfully!");
        return 0;
    }

    private int RunExportWithPresetScope(BuildContext context, string targetPath)
    {
        IReadOnlyDictionary<string, string> overrides = GetPresetOptionOverrides(context);
        using var scope = new ExportPresetsScope(context.ProjectDir, PresetName, overrides);

        string modeName = context.Options.DebugMode ? "Debug" : "Release";
        ConsoleLog.Step($"\n{ExportStepLabel} Exporting {PresetName} ({modeName}) via Godot...");
        Directory.CreateDirectory(context.OutDir);

        string exportModeFlag = context.Options.DebugMode ? "--export-debug" : "--export-release";
        IReadOnlyDictionary<string, string>? env = GetExportEnvironmentOverrides(context);
        int exitCode = ProcessRunner.RunGodotExport(
            context.GodotExe!,
            ["--headless", "--path", context.ProjectDir, exportModeFlag, PresetName, targetPath],
            context.RepoRoot,
            targetPath,
            LogPrefix,
            env);

        if (exitCode == 0 && OutputExists(context, targetPath)) return 0;

        ConsoleLog.Error(LogPrefix, $"Godot export failed with exit code {exitCode}. Target: {targetPath}");
        return exitCode != 0 ? exitCode : 1;
    }
}
