namespace BuildTool.Targets;

public sealed record ReleaseJobSpec(string TargetName, string? Architecture, string DisplayName);
