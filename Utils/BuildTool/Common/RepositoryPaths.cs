using System.Xml.Linq;

namespace BuildTool.Common;

public static class RepositoryPaths
{
    private const string SolutionFileName = "OrbinautFrameworkG.slnx";
    private const string DefaultGodotVersion = "4.8.0";

    public static string FindRepositoryRoot(string startDirectory)
    {
        string? found = SearchUpward(startDirectory) ?? SearchUpward(AppContext.BaseDirectory);
        if (found is not null) return found;

        throw new DirectoryNotFoundException(
            $"Could not find {SolutionFileName} in this directory or a parent directory.");
    }

    public static string ReadGodotVersion(string repoRoot)
    {
        string propsPath = Path.Combine(repoRoot, "Directory.Build.props");
        if (!File.Exists(propsPath)) return DefaultGodotVersion;

        try
        {
            var doc = XDocument.Load(propsPath);
            string? value = doc.Descendants("TwoDogGodotVersion").FirstOrDefault()?.Value.Trim();
            return string.IsNullOrWhiteSpace(value) ? DefaultGodotVersion : value;
        }
        catch (Exception)
        {
            return DefaultGodotVersion;
        }
    }

    private static string? SearchUpward(string? startDirectory)
    {
        if (string.IsNullOrWhiteSpace(startDirectory)) return null;

        var directory = new DirectoryInfo(startDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, SolutionFileName))) return directory.FullName;

            directory = directory.Parent;
        }

        return null;
    }
}
