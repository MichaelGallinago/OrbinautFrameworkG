namespace BuildTool.Common;

public static class ToolResolver
{
    public static string? ResolveExecutable(params string?[] candidates)
    {
        foreach (string? candidate in candidates)
        {
            if (string.IsNullOrWhiteSpace(candidate)) continue;
            if (File.Exists(candidate)) return Path.GetFullPath(candidate);

            string? inPath = FindOnPath(candidate);
            if (inPath is not null) return inPath;
        }

        return null;
    }

    public static string? ResolveGodotExecutable(string? explicitPath, string godotVersion)
    {
        string? envGodot = Environment.GetEnvironmentVariable("GODOT_EXE");
        if (OperatingSystem.IsMacOS())
            return ResolveExecutable(
                explicitPath,
                envGodot,
                "/Applications/Godot_mono.app/Contents/MacOS/Godot",
                "/Applications/Godot.app/Contents/MacOS/Godot",
                "godot");

        if (OperatingSystem.IsLinux())
            return ResolveExecutable(
                explicitPath,
                envGodot,
                "godot.linuxbsd.editor.x86_64.mono",
                "godot.linuxbsd.editor.arm64.mono",
                "godot4",
                "godot");

        return ResolveExecutable(
            explicitPath,
            envGodot,
            $"Godot_v{godotVersion}-stable_mono_win64.exe",
            $"Godot_v{godotVersion}-stable_mono_win64_console.exe",
            $"Godot_v{godotVersion}-stable_mono_winarm64.exe",
            $"Godot_v{godotVersion}-stable_mono_winarm64_console.exe",
            "godot.windows.editor.x86_64.mono.console.exe",
            "godot.windows.editor.x86_64.mono.exe",
            "godot.windows.editor.arm64.mono.console.exe",
            "godot.windows.editor.arm64.mono.exe",
            "godot.exe",
            "godot");
    }

    public static string? ResolveUpx(string? explicitPath) =>
        ResolveExecutable(explicitPath, Environment.GetEnvironmentVariable("UPX_EXE"), "upx.exe", "upx");

    public static string? ResolveSevenZip(string? explicitPath)
    {
        string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string? scoop7Z = string.IsNullOrWhiteSpace(userProfile)
            ? null
            : Path.Combine(userProfile, "scoop", "shims", "7z.exe");
        string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        string? programFiles7Z = string.IsNullOrWhiteSpace(programFiles)
            ? null
            : Path.Combine(programFiles, "7-Zip", "7z.exe");

        return ResolveExecutable(
            explicitPath,
            Environment.GetEnvironmentVariable("SEVEN_ZIP_EXE"),
            "7z.exe",
            "7z",
            scoop7Z,
            programFiles7Z);
    }

    public static string? ResolveTar() => ResolveExecutable(null, "tar.exe", "tar");

    public static string GetGodotConfigDirectory()
    {
        if (OperatingSystem.IsWindows())
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            return Path.Combine(appData, "Godot");
        }

        string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (OperatingSystem.IsMacOS()) return Path.Combine(userProfile, "Library", "Application Support", "Godot");

        string? xdgConfig = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
        string configHome = !string.IsNullOrEmpty(xdgConfig)
            ? xdgConfig
            : Path.Combine(userProfile, ".config");
        return Path.Combine(configHome, "godot");
    }

    public static string GetGodotDataDirectory()
    {
        if (OperatingSystem.IsWindows())
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            return Path.Combine(appData, "Godot");
        }

        string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (OperatingSystem.IsMacOS()) return Path.Combine(userProfile, "Library", "Application Support", "Godot");

        string? xdgData = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
        string dataHome = !string.IsNullOrEmpty(xdgData)
            ? xdgData
            : Path.Combine(userProfile, ".local", "share");
        return Path.Combine(dataHome, "godot");
    }

    private static string? FindOnPath(string binaryName)
    {
        string? pathEnv = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrWhiteSpace(pathEnv)) return null;

        foreach (string part in pathEnv.Split(Path.PathSeparator,
                     StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            try
            {
                string full = Path.Combine(part, binaryName);
                if (File.Exists(full)) return Path.GetFullPath(full);

                if (!OperatingSystem.IsWindows() ||
                    binaryName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                    continue;

                string exeFull = Path.Combine(part, binaryName + ".exe");
                if (File.Exists(exeFull)) return Path.GetFullPath(exeFull);
            }
            catch (Exception)
            {
                // Ignored
            }

        return null;
    }
}
