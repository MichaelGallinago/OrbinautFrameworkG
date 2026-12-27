namespace BuildTool.Targets;

public sealed record ExportJobHandle(
    int ExportExitCode,
    string OutDir,
    string TargetPath,
    Func<int>? PostProcessAction)
{
    public static ExportJobHandle Failed(int exitCode) => new(exitCode, string.Empty, string.Empty, null);
    public static ExportJobHandle DryRun(string outDir) => new(0, outDir, string.Empty, null);
}
