namespace BuildTool.Common;

public sealed class ExportPresetsScope : IDisposable
{
    private readonly string? _originalContent;
    private readonly string _presetsPath;

    public ExportPresetsScope(
        string projectDir,
        string presetName,
        IReadOnlyDictionary<string, string> overrides)
    {
        _presetsPath = Path.Combine(projectDir, "export_presets.cfg");
        if (!File.Exists(_presetsPath)) return;

        _originalContent = File.ReadAllText(_presetsPath);
        if (overrides.Count == 0) return;

        string updated = _originalContent;
        foreach ((string key, string value) in overrides)
            updated = ExportPresetsFile.SetPresetOption(updated, presetName, key, value);

        if (!string.Equals(updated, _originalContent, StringComparison.Ordinal))
            File.WriteAllText(_presetsPath, updated);
    }

    public void Dispose()
    {
        if (_originalContent is not null && File.Exists(_presetsPath))
            File.WriteAllText(_presetsPath, _originalContent);
    }
}
