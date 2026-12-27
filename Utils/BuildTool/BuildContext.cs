namespace BuildTool;

public sealed record BuildContext(
    string RepoRoot,
    string ProjectDir,
    string OutDir,
    string GodotVersion,
    string? GodotExe,
    string? UpxExe,
    BuildOptions Options);
