namespace BuildTool.Common;

public static class ExportPresetsFile
{
    public static bool HasPlatform(string content, string platform) =>
        content.Contains($"platform=\"{platform}\"", StringComparison.Ordinal);

    public static string? FindOptionsSectionHeader(string content, string presetName)
    {
        var targetNameLine = $"name=\"{presetName}\"";
        var searchIndex = 0;

        while (searchIndex < content.Length)
        {
            int headerStart = content.IndexOf("[preset.", searchIndex, StringComparison.Ordinal);
            if (headerStart < 0) return null;

            int headerEnd = content.IndexOf(']', headerStart);
            if (headerEnd < 0) return null;

            string header = content[headerStart..(headerEnd + 1)];
            if (!header.EndsWith(".options]", StringComparison.Ordinal))
            {
                int nextSection = content.IndexOf("\n[preset.", headerEnd, StringComparison.Ordinal);
                int sectionEnd = nextSection >= 0 ? nextSection : content.Length;
                string sectionBody = content[headerStart..sectionEnd];
                if (sectionBody.Contains(targetNameLine, StringComparison.Ordinal))
                {
                    string prefix = header[..^1];
                    return $"{prefix}.options]";
                }
            }

            searchIndex = headerEnd + 1;
        }

        return null;
    }

    public static string SetPresetOption(string content, string presetName, string key, string value)
    {
        string? sectionHeader = FindOptionsSectionHeader(content, presetName);
        if (sectionHeader is null) return content;

        int sectionIndex = content.IndexOf(sectionHeader, StringComparison.Ordinal);
        if (sectionIndex < 0) return content;

        int nextSectionIndex =
            content.IndexOf("\n[preset.", sectionIndex + sectionHeader.Length, StringComparison.Ordinal);
        int sectionEnd = nextSectionIndex >= 0 ? nextSectionIndex : content.Length;

        string keyPrefix = key + "=";
        int count = sectionEnd - sectionIndex;
        int keyIndex = content.IndexOf(keyPrefix, sectionIndex, count, StringComparison.Ordinal);
        if (keyIndex < 0)
        {
            string lineEnding = content.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
            var insertLine = $"{key}={value}{lineEnding}";
            string prefix = sectionEnd > 0 && content[sectionEnd - 1] != '\n' ? lineEnding : string.Empty;
            return content[..sectionEnd] + prefix + insertLine + content[sectionEnd..];
        }

        int lineEnd = content.IndexOf('\n', keyIndex);
        if (lineEnd < 0)
            lineEnd = content.Length;
        else if (lineEnd > keyIndex && content[lineEnd - 1] == '\r') lineEnd--;

        return content[..keyIndex] + $"{key}={value}" + content[lineEnd..];
    }
}
