namespace BuildTool.Targets;

public sealed record ReleaseJobResult(
    string DisplayName,
    string Status,
    TimeSpan ExportDuration,
    TimeSpan PostDuration,
    string OutputOrReason);
