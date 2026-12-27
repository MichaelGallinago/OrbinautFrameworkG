namespace BuildTool.Targets;

public interface IBuildTarget
{
    string Name { get; }
    IReadOnlyList<string> Aliases { get; }
    string Description { get; }
    IReadOnlyList<string> ReleaseArchitectures { get; }
    bool IsSupportedOnCurrentHost(out string? skipReason);
    string GetRelativeOutDirName(string? architecture);
    ExportJobHandle ExecuteExportPhase(BuildOptions options, string repoRoot);
    int Execute(BuildOptions options, string repoRoot);
    void PrintHelp();
}
