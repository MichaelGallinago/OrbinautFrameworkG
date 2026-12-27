using System.IO.Compression;
using BuildTool.Common;

namespace BuildTool.Targets;

public static class AndroidEnvironment
{
    private const string DefaultKeystoreUser = "androiddebugkey";
    private const string DefaultKeystorePass = "android";

    public static string? ResolveAndroidSdk(string? explicitPath)
    {
        if (!string.IsNullOrWhiteSpace(explicitPath) && Directory.Exists(explicitPath) && IsValidSdk(explicitPath))
            return Path.GetFullPath(explicitPath);

        string? envHome = Environment.GetEnvironmentVariable("ANDROID_HOME");
        if (!string.IsNullOrWhiteSpace(envHome) && Directory.Exists(envHome) && IsValidSdk(envHome))
            return Path.GetFullPath(envHome);

        string? envRoot = Environment.GetEnvironmentVariable("ANDROID_SDK_ROOT");
        if (!string.IsNullOrWhiteSpace(envRoot) && Directory.Exists(envRoot) && IsValidSdk(envRoot))
            return Path.GetFullPath(envRoot);

        foreach (string candidate in GetDefaultAndroidSdkCandidates())
            if (Directory.Exists(candidate) && IsValidSdk(candidate))
                return Path.GetFullPath(candidate);

        return null;
    }

    public static string? ResolveAndroidNdk(string? explicitPath, string sdkPath)
    {
        if (!string.IsNullOrWhiteSpace(explicitPath) && Directory.Exists(explicitPath))
            return Path.GetFullPath(explicitPath);

        string? envNdk = Environment.GetEnvironmentVariable("ANDROID_NDK_HOME")
                         ?? Environment.GetEnvironmentVariable("ANDROID_NDK_ROOT")
                         ?? Environment.GetEnvironmentVariable("NDK_HOME");
        if (!string.IsNullOrWhiteSpace(envNdk) && Directory.Exists(envNdk)) return Path.GetFullPath(envNdk);

        string sdkNdkDir = Path.Combine(sdkPath, "ndk");
        if (!Directory.Exists(sdkNdkDir)) return null;

        string[] dirs = Directory.GetDirectories(sdkNdkDir);
        if (dirs.Length == 0) return null;

        Array.Sort(dirs, StringComparer.Ordinal);
        return Path.GetFullPath(dirs[^1]);
    }

    public static string? ResolveJavaSdk(string? explicitPath)
    {
        if (!string.IsNullOrWhiteSpace(explicitPath) && Directory.Exists(explicitPath) && IsValidJdk(explicitPath))
            return Path.GetFullPath(explicitPath);

        string? envJava = Environment.GetEnvironmentVariable("JAVA_HOME");
        if (!string.IsNullOrWhiteSpace(envJava) && Directory.Exists(envJava) && IsValidJdk(envJava))
            return Path.GetFullPath(envJava);

        if (!OperatingSystem.IsWindows())
            return OperatingSystem.IsMacOS()
                ? FindLatestJdkInDirectory("/Library/Java/JavaVirtualMachines", true)
                : FindLatestJdkInDirectory("/usr/lib/jvm");

        string progFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        return FindLatestJdkInDirectory(Path.Combine(progFiles, "Java"))
               ?? FindLatestJdkInDirectory(Path.Combine(progFiles, "Eclipse Adoptium"));
    }

    public static string? ResolveKeystore(string? explicitPath, string jdkPath)
    {
        if (!string.IsNullOrWhiteSpace(explicitPath) && File.Exists(explicitPath))
            return Path.GetFullPath(explicitPath);

        string godotDataDir = ToolResolver.GetGodotDataDirectory();
        string godotKeystore = Path.Combine(godotDataDir, "keystores", "debug.keystore");
        if (File.Exists(godotKeystore)) return Path.GetFullPath(godotKeystore);

        string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string androidKeystore = Path.Combine(userProfile, ".android", "debug.keystore");
        if (File.Exists(androidKeystore)) return Path.GetFullPath(androidKeystore);

        Directory.CreateDirectory(Path.Combine(godotDataDir, "keystores"));
        string keytoolName = OperatingSystem.IsWindows() ? "keytool.exe" : "keytool";
        string keytoolExe = Path.Combine(jdkPath, "bin", keytoolName);
        if (!File.Exists(keytoolExe)) return null;

        Console.WriteLine("Generating debug keystore via keytool...");
        int exitCode = ProcessRunner.RunProcess(
            keytoolExe,
            [
                "-keyalg", "RSA",
                "-genkeypair",
                "-alias", DefaultKeystoreUser,
                "-keypass", DefaultKeystorePass,
                "-keystore", godotKeystore,
                "-storepass", DefaultKeystorePass,
                "-dname", "CN=Android Debug,O=Android,C=US",
                "-validity", "10000",
                "-deststoretype", "pkcs12"
            ],
            godotDataDir);

        return exitCode == 0 && File.Exists(godotKeystore) ? Path.GetFullPath(godotKeystore) : null;
    }

    public static string? ResolveAdb(string sdkPath)
    {
        string adbName = OperatingSystem.IsWindows() ? "adb.exe" : "adb";
        string adb = Path.Combine(sdkPath, "platform-tools", adbName);
        return File.Exists(adb) ? adb : ToolResolver.ResolveExecutable(null, adbName);
    }

    public static void SyncGodotEditorSettings(
        string godotVersion,
        string sdkPath,
        string ndkPath,
        string jdkPath,
        string keystorePath)
    {
        string[] parts = godotVersion.Split('.');
        string majorMinor = parts.Length >= 2 ? $"{parts[0]}.{parts[1]}" : "4.7";
        string major = parts.Length >= 1 ? parts[0] : "4";

        string godotConfigDir = ToolResolver.GetGodotConfigDirectory();
        string[] targetSettingsFiles =
        [
            Path.Combine(godotConfigDir, $"editor_settings-{majorMinor}.tres"),
            Path.Combine(godotConfigDir, $"editor_settings-{major}.tres")
        ];

        var settingsToSet = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["export/android/android_sdk_path"] = $"\"{sdkPath.Replace('\\', '/')}\"",
            ["export/android/android_ndk_path"] = $"\"{ndkPath.Replace('\\', '/')}\"",
            ["export/android/java_sdk_path"] = $"\"{jdkPath.Replace('\\', '/')}\"",
            ["export/android/debug_keystore"] = $"\"{keystorePath.Replace('\\', '/')}\"",
            ["export/android/debug_keystore_user"] = $"\"{DefaultKeystoreUser}\"",
            ["export/android/debug_keystore_pass"] = $"\"{DefaultKeystorePass}\""
        };

        foreach (string settingsPath in targetSettingsFiles)
            if (File.Exists(settingsPath))
                UpdateEditorSettingsFile(settingsPath, settingsToSet);
    }

    public static void EnsureAndroidBuildTemplate(string projectDir, string godotVersion)
    {
        string androidDir = Path.Combine(projectDir, "android");
        string targetDir = Path.Combine(androidDir, "build");
        string buildGradle = Path.Combine(targetDir, "build.gradle");
        string buildVersionFile = Path.Combine(androidDir, ".build_version");
        string gdIgnoreFile = Path.Combine(androidDir, ".gdignore");
        if (File.Exists(buildGradle) && File.Exists(buildVersionFile) && File.Exists(gdIgnoreFile)) return;

        string? godotSource = Environment.GetEnvironmentVariable("GODOT_SOURCE_DIR")
                              ?? Environment.GetEnvironmentVariable("GODOT_DIR");
        if (!string.IsNullOrWhiteSpace(godotSource))
        {
            string sourceJavaDir = Path.Combine(godotSource, "platform", "android", "java");
            if (Directory.Exists(sourceJavaDir) && File.Exists(Path.Combine(sourceJavaDir, "build.gradle")))
            {
                if (!File.Exists(buildGradle))
                {
                    Console.WriteLine("Installing Android build template from Godot source...");
                    Directory.CreateDirectory(targetDir);
                    CopyDirectory(sourceJavaDir, targetDir);
                }

                WriteBuildVersion(buildVersionFile, godotSource, $"{godotVersion}.stable.mono");
                EnsureGdIgnore(gdIgnoreFile);
                return;
            }
        }

        string godotDataDir = ToolResolver.GetGodotDataDirectory();
        string[] templateVersions = [$"{godotVersion}.stable.mono", $"{godotVersion}.a.mono"];
        foreach (string version in templateVersions)
        {
            string templateDir = Path.Combine(godotDataDir, "export_templates", version);
            string templateZip = Path.Combine(templateDir, "android_source.zip");
            if (!File.Exists(templateZip)) continue;

            if (!File.Exists(buildGradle))
            {
                Console.WriteLine($"Extracting Android build template from {version}/android_source.zip...");
                Directory.CreateDirectory(targetDir);
                ZipFile.ExtractToDirectory(
                    templateZip, targetDir, true);
            }

            WriteBuildVersion(buildVersionFile, templateDir, version);
            EnsureGdIgnore(gdIgnoreFile);
            return;
        }
    }

    public static Dictionary<string, string> BuildKeystoreEnvironment(BuildOptions options, string keystorePath)
    {
        var env = new Dictionary<string, string>(StringComparer.Ordinal);
        bool explicitKeystore = !string.IsNullOrWhiteSpace(options.KeystorePath);
        string normalizedKeystore = keystorePath.Replace('\\', '/');

        SetKeystoreEnvIfUnset(
            env, "GODOT_ANDROID_KEYSTORE_DEBUG_PATH", normalizedKeystore, explicitKeystore);
        SetKeystoreEnvIfUnset(
            env, "GODOT_ANDROID_KEYSTORE_DEBUG_USER", DefaultKeystoreUser, explicitKeystore);
        SetKeystoreEnvIfUnset(
            env, "GODOT_ANDROID_KEYSTORE_DEBUG_PASSWORD", DefaultKeystorePass, explicitKeystore);

        if (options.DebugMode) return env;

        SetKeystoreEnvIfUnset(
            env, "GODOT_ANDROID_KEYSTORE_RELEASE_PATH", normalizedKeystore, explicitKeystore);
        SetKeystoreEnvIfUnset(
            env, "GODOT_ANDROID_KEYSTORE_RELEASE_USER", DefaultKeystoreUser, explicitKeystore);
        SetKeystoreEnvIfUnset(
            env, "GODOT_ANDROID_KEYSTORE_RELEASE_PASSWORD", DefaultKeystorePass, explicitKeystore);

        return env;
    }

    private static void SetKeystoreEnvIfUnset(
        Dictionary<string, string> env,
        string variableName,
        string value,
        bool overwrite)
    {
        if (overwrite || string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(variableName)))
            env[variableName] = value;
    }

    private static void UpdateEditorSettingsFile(string settingsPath, Dictionary<string, string> settingsToSet)
    {
        string[] lines = File.ReadAllLines(settingsPath);
        var updatedLines = new List<string>(lines.Length + settingsToSet.Count);
        var handledKeys = new HashSet<string>(StringComparer.Ordinal);

        foreach (string line in lines)
        {
            var matched = false;
            foreach ((string key, string val) in settingsToSet)
            {
                if (!line.StartsWith(key + " = ", StringComparison.Ordinal) &&
                    !line.StartsWith(key + "=", StringComparison.Ordinal))
                    continue;

                updatedLines.Add($"{key} = {val}");
                handledKeys.Add(key);
                matched = true;
                break;
            }

            if (!matched) updatedLines.Add(line);
        }

        foreach ((string key, string val) in settingsToSet)
            if (!handledKeys.Contains(key))
                updatedLines.Add($"{key} = {val}");

        File.WriteAllLines(settingsPath, updatedLines);
        Console.WriteLine($"[Settings] Updated Android paths in {Path.GetFileName(settingsPath)}");
    }

    private static IEnumerable<string> GetDefaultAndroidSdkCandidates()
    {
        string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        if (OperatingSystem.IsWindows())
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (!string.IsNullOrWhiteSpace(localAppData)) yield return Path.Combine(localAppData, "Android", "Sdk");

            string systemRoot = Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\";
            yield return Path.Combine(systemRoot, "Android", "Sdk");
            yield break;
        }

        if (OperatingSystem.IsMacOS() && !string.IsNullOrWhiteSpace(userProfile))
        {
            yield return Path.Combine(userProfile, "Library", "Android", "sdk");
            yield break;
        }

        if (!string.IsNullOrWhiteSpace(userProfile)) yield return Path.Combine(userProfile, "Android", "Sdk");
    }

    private static bool IsValidSdk(string path) =>
        Directory.Exists(Path.Combine(path, "platform-tools")) ||
        Directory.Exists(Path.Combine(path, "build-tools")) ||
        Directory.Exists(Path.Combine(path, "platforms"));

    private static string? FindLatestJdkInDirectory(string rootDir, bool macOsBundleLayout = false)
    {
        if (!Directory.Exists(rootDir)) return null;

        string[] subdirs = Directory.GetDirectories(rootDir);
        Array.Sort(subdirs, StringComparer.Ordinal);
        for (int i = subdirs.Length - 1; i >= 0; i--)
        {
            string candidate = macOsBundleLayout
                ? Path.Combine(subdirs[i], "Contents", "Home")
                : subdirs[i];
            if (IsValidJdk(candidate)) return Path.GetFullPath(candidate);
        }

        return null;
    }

    private static bool IsValidJdk(string path) =>
        File.Exists(Path.Combine(path, "bin", "javac.exe")) ||
        File.Exists(Path.Combine(path, "bin", "javac")) ||
        File.Exists(Path.Combine(path, "bin", "java.exe")) ||
        File.Exists(Path.Combine(path, "bin", "java"));

    private static void EnsureGdIgnore(string gdIgnoreFile)
    {
        if (File.Exists(gdIgnoreFile)) return;

        string? parentDir = Path.GetDirectoryName(gdIgnoreFile);
        if (!string.IsNullOrWhiteSpace(parentDir)) Directory.CreateDirectory(parentDir);

        File.WriteAllText(gdIgnoreFile, string.Empty);
    }

    private static void WriteBuildVersion(string buildVersionFile, string templateDir, string fallbackVersion)
    {
        if (File.Exists(buildVersionFile)) return;

        string versionTxt = Path.Combine(templateDir, "version.txt");
        string versionContent = File.Exists(versionTxt)
            ? File.ReadAllText(versionTxt).Trim()
            : fallbackVersion;

        string? parentDir = Path.GetDirectoryName(buildVersionFile);
        if (!string.IsNullOrWhiteSpace(parentDir)) Directory.CreateDirectory(parentDir);

        File.WriteAllText(buildVersionFile, versionContent + "\n");
    }

    private static void CopyDirectory(string sourceDir, string targetDir)
    {
        var stack = new Stack<(string Source, string Target)>();
        stack.Push((sourceDir, targetDir));

        while (stack.Count > 0)
        {
            (string currentSource, string currentTarget) = stack.Pop();
            Directory.CreateDirectory(currentTarget);

            foreach (string file in Directory.GetFiles(currentSource))
                File.Copy(file, Path.Combine(currentTarget, Path.GetFileName(file)), true);

            foreach (string subDir in Directory.GetDirectories(currentSource))
            {
                string dirName = Path.GetFileName(subDir);
                if (dirName.Equals(".gradle", StringComparison.OrdinalIgnoreCase) ||
                    dirName.Equals("build", StringComparison.OrdinalIgnoreCase))
                    continue;

                stack.Push((subDir, Path.Combine(currentTarget, dirName)));
            }
        }
    }
}
