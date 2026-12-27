#:property TargetFramework=net10.0
#:property Nullable=enable
#:property TreatWarningsAsErrors=true
#:property PublishAot=false

using System.Diagnostics;

return GodotTemplateBuilder.Run(args);

/// <summary>
///     Automates minimal Godot export template builds for Web and Windows platforms.
/// </summary>
public static class GodotTemplateBuilder
{
    private const string DefaultProfileFileName = "minimal_2d.py";

    private const string Minimal2DProfileContent =
        "vulkan = \"no\"\r\n" +
        "optimize = \"size\"\r\n" +
        "lto = \"full\"\r\n" +
        "debug_symbols = \"no\"\r\n" +
        "disable_path_overrides = \"no\"\r\n" +
        "module_text_server_adv_enabled = \"no\"\r\n" +
        "module_text_server_fb_enabled = \"yes\"\r\n" +
        "module_astcenc_enabled = \"no\"\r\n" +
        "module_basis_universal_enabled = \"no\"\r\n" +
        "module_betsy_enabled = \"no\"\r\n" +
        "module_bmp_enabled = \"no\"\r\n" +
        "module_camera_enabled = \"no\"\r\n" +
        "module_csg_enabled = \"no\"\r\n" +
        "module_cvtt_enabled = \"no\"\r\n" +
        "module_dds_enabled = \"no\"\r\n" +
        "module_enet_enabled = \"no\"\r\n" +
        "module_etcpak_enabled = \"no\"\r\n" +
        "module_fbx_enabled = \"no\"\r\n" +
        "module_gltf_enabled = \"no\"\r\n" +
        "module_gridmap_enabled = \"no\"\r\n" +
        "module_hdr_enabled = \"no\"\r\n" +
        "module_interactive_music_enabled = \"no\"\r\n" +
        "module_jolt_physics_enabled = \"no\"\r\n" +
        "module_jpg_enabled = \"no\"\r\n" +
        "module_jsonrpc_enabled = \"no\"\r\n" +
        "module_lightmapper_rd_enabled = \"no\"\r\n" +
        "module_mbedtls_enabled = \"no\"\r\n" +
        "module_meshoptimizer_enabled = \"no\"\r\n" +
        "module_minimp3_enabled = \"no\"\r\n" +
        "module_mobile_vr_enabled = \"no\"\r\n" +
        "module_mp3_enabled = \"no\"\r\n" +
        "module_multiplayer_enabled = \"no\"\r\n" +
        "module_msdfgen_enabled = \"no\"\r\n" +
        "module_navigation_enabled = \"no\"\r\n" +
        "module_navigation_3d_enabled = \"no\"\r\n" +
        "module_noise_enabled = \"no\"\r\n" +
        "module_openxr_enabled = \"no\"\r\n" +
        "module_raycast_enabled = \"no\"\r\n" +
        "module_svg_enabled = \"no\"\r\n" +
        "module_theora_enabled = \"no\"\r\n" +
        "module_tinyexr_enabled = \"no\"\r\n" +
        "module_tga_enabled = \"no\"\r\n" +
        "module_upnp_enabled = \"no\"\r\n" +
        "module_vhacd_enabled = \"no\"\r\n" +
        "module_visual_shader_enabled = \"no\"\r\n" +
        "module_webrtc_enabled = \"no\"\r\n" +
        "module_websocket_enabled = \"no\"\r\n" +
        "module_webxr_enabled = \"no\"\r\n" +
        "module_xatlas_unwrap_enabled = \"no\"\r\n" +
        "module_zip_enabled = \"no\"\r\n" +
        "module_ogg_enabled = \"yes\"\r\n" +
        "module_vorbis_enabled = \"yes\"\r\n" +
        "module_mono_enabled = \"yes\"\r\n" +
        "production = \"yes\"\r\n";

    /// <summary>
    ///     Executes the Godot template build utility.
    /// </summary>
    public static int Run(string[] args)
    {
        BuildOptions options;
        try
        {
            options = ParseArguments(args);
        }
        catch (ArgumentException ex)
        {
            Console.Error.WriteLine($"[TemplateBuilder] Error: {ex.Message}");
            PrintUsage();
            return 1;
        }

        List<BuildCommand> commands = CreateBuildCommands(options);

        if (!options.DryRun) return ExecuteBuild(options, commands);

        PrintDryRun(options, commands);
        return 0;
    }

    private static BuildOptions ParseArguments(string[] args)
    {
        string? godotDir = Environment.GetEnvironmentVariable("GODOT_DIR")
                           ?? Environment.GetEnvironmentVariable("GODOT_REPO");
        TargetPlatform platform = TargetPlatform.All;
        var architecture = "x86_64";
        string? profileFilePath = null;
        var dryRun = false;
        int jobs = Environment.ProcessorCount;

        for (var i = 0; i < args.Length; i++)
        {
            string arg = args[i];

            if (IsOption(arg, "-GodotDir", "--godot-dir"))
            {
                godotDir = ParsePath(args, ref i, "-GodotDir");
            }
            else if (IsOption(arg, "-Platform", "--platform"))
            {
                platform = ParsePlatform(args, ref i);
            }
            else if (IsOption(arg, "-Arch", "--arch"))
            {
                architecture = ParseArchitecture(args, ref i);
            }
            else if (IsOption(arg, "-ProfileFile", "--profile-file", "--profile"))
            {
                profileFilePath = ParsePath(args, ref i, "-ProfileFile");
            }
            else if (IsOption(arg, "-DryRun", "--dry-run"))
            {
                dryRun = true;
            }
            else if (IsOption(arg, "-Jobs", "--jobs"))
            {
                jobs = ParseJobs(args, ref i);
            }
            else if (IsOption(arg, "-Help", "--help", "-h"))
            {
                PrintUsage();
                Environment.Exit(0);
            }
            else
            {
                throw new ArgumentException($"Unknown argument: {arg}");
            }
        }

        if (string.IsNullOrWhiteSpace(godotDir))
            throw new ArgumentException(
                "Godot directory must be specified via -GodotDir or GODOT_DIR environment variable.");

        profileFilePath ??= ResolveDefaultProfilePath(godotDir);

        return new BuildOptions
        {
            GodotDirectory = godotDir,
            Platform = platform,
            Architecture = architecture,
            ProfileFilePath = profileFilePath,
            Jobs = jobs,
            DryRun = dryRun
        };
    }

    private static bool IsOption(string arg, string name1, string name2) =>
        arg.Equals(name1, StringComparison.OrdinalIgnoreCase) ||
        arg.Equals(name2, StringComparison.OrdinalIgnoreCase);

    private static bool IsOption(string arg, string name1, string name2, string name3) =>
        arg.Equals(name1, StringComparison.OrdinalIgnoreCase) ||
        arg.Equals(name2, StringComparison.OrdinalIgnoreCase) ||
        arg.Equals(name3, StringComparison.OrdinalIgnoreCase);

    private static string ParsePath(string[] args, ref int index, string optionName)
    {
        if (index + 1 >= args.Length || args[index + 1].StartsWith("-", StringComparison.Ordinal))
            throw new ArgumentException($"Missing value for {optionName}.");

        index++;
        return Path.GetFullPath(args[index]);
    }

    private static TargetPlatform ParsePlatform(string[] args, ref int index)
    {
        if (index + 1 >= args.Length || args[index + 1].StartsWith("-", StringComparison.Ordinal))
            throw new ArgumentException("Missing value for -Platform.");

        index++;
        string value = args[index];
        if (value.Equals("web", StringComparison.OrdinalIgnoreCase)) return TargetPlatform.Web;
        if (value.Equals("windows", StringComparison.OrdinalIgnoreCase)) return TargetPlatform.Windows;
        if (value.Equals("all", StringComparison.OrdinalIgnoreCase)) return TargetPlatform.All;

        throw new ArgumentException($"Invalid platform: {value}. Expected Web, Windows, or All.");
    }

    private static string ParseArchitecture(string[] args, ref int index)
    {
        if (index + 1 >= args.Length || args[index + 1].StartsWith('-'))
            throw new ArgumentException("Missing value for -Arch.");

        index++;
        string value = args[index].ToLowerInvariant();
        if (value == "x86") value = "x86_32";

        return value is not ("x86_64" or "x86_32" or "arm64")
            ? throw new ArgumentException($"Invalid architecture: {value}. Expected x86_64, x86_32, or arm64.")
            : value;
    }

    private static int ParseJobs(string[] args, ref int index)
    {
        if (index + 1 >= args.Length || !int.TryParse(args[++index], out int parsedJobs) || parsedJobs <= 0)
            throw new ArgumentException("Invalid value for -Jobs. Must be a positive integer.");

        return parsedJobs;
    }

    private static string ResolveDefaultProfilePath(string godotDir) => Path.Combine(godotDir, DefaultProfileFileName);

    private static List<BuildCommand> CreateBuildCommands(BuildOptions options)
    {
        (string ArgumentValue, string DisplayValue) profileArgument =
            FormatProfileArgument(options.GodotDirectory, options.ProfileFilePath);
        var commands = new List<BuildCommand>(2);

        if (options.Platform is TargetPlatform.Web or TargetPlatform.All)
        {
            var webArgs = new List<string>
            {
                "p=web",
                "target=template_release",
                $"-j{options.Jobs}",
                $"profile={profileArgument.ArgumentValue}"
            };
            string webDisplay =
                $"scons p=web target=template_release -j{options.Jobs} profile={profileArgument.DisplayValue}";
            commands.Add(new BuildCommand("Web", webArgs, webDisplay));
        }

        if (options.Platform is not (TargetPlatform.Windows or TargetPlatform.All)) return commands;

        var winArgs = new List<string>
        {
            "p=windows",
            $"arch={options.Architecture}",
            "target=template_release",
            $"-j{options.Jobs}",
            $"profile={profileArgument.ArgumentValue}"
        };
        string winDisplay =
            $"scons p=windows arch={options.Architecture} target=template_release " +
            $"-j{options.Jobs} profile={profileArgument.DisplayValue}";
        commands.Add(new BuildCommand("Windows", winArgs, winDisplay));

        return commands;
    }

    private static (string ArgumentValue, string DisplayValue) FormatProfileArgument(string godotDir,
        string profilePath)
    {
        string rawValue = profilePath.StartsWith(godotDir, StringComparison.OrdinalIgnoreCase)
            ? Path.GetRelativePath(godotDir, profilePath)
            : profilePath;

        string displayValue = rawValue.Contains(' ') ? $"\"{rawValue}\"" : rawValue;
        return (rawValue, displayValue);
    }

    private static string? FindRepositoryRoot(string startDirectory)
    {
        var directory = new DirectoryInfo(startDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "OrbinautFrameworkG.slnx"))) return directory.FullName;
            directory = directory.Parent;
        }

        return null;
    }

    private static string GetDefaultProfileContent()
    {
        string? repoRoot = FindRepositoryRoot(Environment.CurrentDirectory);
        if (repoRoot is null) return Minimal2DProfileContent;

        string repoProfile = Path.Combine(repoRoot, "Utils", "Build", DefaultProfileFileName);
        return File.Exists(repoProfile)
            ? File.ReadAllText(repoProfile)
            : Minimal2DProfileContent;
    }

    private static string GetProfileContent(string profileFilePath)
    {
        if (File.Exists(profileFilePath)) return File.ReadAllText(profileFilePath);

        return GetDefaultProfileContent();
    }

    private static void PrintDryRun(BuildOptions options, IReadOnlyList<BuildCommand> commands)
    {
        Console.WriteLine("[TemplateBuilder] Dry run configuration:");
        Console.WriteLine($"  Godot fork directory: {options.GodotDirectory}");
        Console.WriteLine($"  Target platform:      {options.Platform}");
        Console.WriteLine($"  Target architecture:  {options.Architecture}");
        Console.WriteLine($"  Parallel build jobs:  {options.Jobs}");
        Console.WriteLine($"  Profile path:         {options.ProfileFilePath}");
        Console.WriteLine($"[TemplateBuilder] Profile content ({Path.GetFileName(options.ProfileFilePath)}):");
        Console.Write(GetProfileContent(options.ProfileFilePath));
        Console.WriteLine("[TemplateBuilder] Planned SCons commands:");
        foreach (BuildCommand command in commands)
            Console.WriteLine($"  [{command.PlatformName}] {command.DisplayCommand}");
    }

    private static int ExecuteBuild(BuildOptions options, IReadOnlyList<BuildCommand> commands)
    {
        if (!Directory.Exists(options.GodotDirectory))
        {
            Console.Error.WriteLine($"[TemplateBuilder] Error: Godot directory not found at '{options.GodotDirectory}'.");
            return 1;
        }

        string sconstructPath = Path.Combine(options.GodotDirectory, "SConstruct");
        if (!File.Exists(sconstructPath))
        {
            Console.Error.WriteLine($"[TemplateBuilder] Error: SConstruct file not found at '{sconstructPath}'.");
            return 1;
        }

        EnsureProfileFileExists(options.ProfileFilePath);

        Console.WriteLine($"[TemplateBuilder] Starting Godot export template builds ({options.Platform}) with {options.Jobs} jobs...");
        var stopwatch = Stopwatch.StartNew();

        foreach (BuildCommand command in commands)
        {
            Console.WriteLine($"[TemplateBuilder] Compiling {command.PlatformName} template...");
            Console.WriteLine($"[TemplateBuilder] Command: {command.DisplayCommand}");
            var stageStopwatch = Stopwatch.StartNew();

            try
            {
                RunSCons(options.GodotDirectory, command.Arguments);
                stageStopwatch.Stop();
                Console.WriteLine($"[TemplateBuilder] {command.PlatformName} completed in " +
                                  $"{stageStopwatch.Elapsed.TotalSeconds:F1}s.");
            }
            catch (Exception ex)
            {
                stageStopwatch.Stop();
                Console.Error.WriteLine($"[TemplateBuilder] Error: {command.PlatformName} failed after " +
                                        $"{stageStopwatch.Elapsed.TotalSeconds:F1}s: {ex.Message}");
                return 1;
            }
        }

        stopwatch.Stop();
        Console.WriteLine($"[TemplateBuilder] All builds finished in {stopwatch.Elapsed.TotalSeconds:F1}s.");
        return 0;
    }

    private static void EnsureProfileFileExists(string profileFilePath)
    {
        if (File.Exists(profileFilePath)) return;

        string? parentDirectory = Path.GetDirectoryName(profileFilePath);
        if (!string.IsNullOrEmpty(parentDirectory) && !Directory.Exists(parentDirectory))
            Directory.CreateDirectory(parentDirectory);

        File.WriteAllText(profileFilePath, GetDefaultProfileContent());
        Console.WriteLine($"[TemplateBuilder] Generated SCons profile at: {profileFilePath}");
    }

    private static void RunSCons(string godotDir, IReadOnlyList<string> arguments)
    {
        var startInfo = new ProcessStartInfo("scons")
        {
            WorkingDirectory = godotDir,
            UseShellExecute = false
        };

        foreach (string argument in arguments) startInfo.ArgumentList.Add(argument);

        using Process process = Process.Start(startInfo) ??
                                throw new InvalidOperationException("Could not start scons process.");
        process.WaitForExit();

        if (process.ExitCode != 0) throw new InvalidOperationException($"scons exited with code {process.ExitCode}.");
    }

    private static void PrintUsage()
    {
        Console.WriteLine("Usage: dotnet run --file Utils/Build/build-godot-templates.cs -- [options]");
        Console.WriteLine();
        Console.WriteLine("Options:");
        Console.WriteLine("  -GodotDir <path>      Path to Godot engine repository " +
                          "(default: GODOT_DIR or GODOT_REPO env var)");
        Console.WriteLine("  -Platform <platform>  Target platform: Web, Windows, or All (default: All)");
        Console.WriteLine("  -Arch <arch>          Target Windows architecture: x86_64, x86_32, or arm64 " +
                          "(default: x86_64)");
        Console.WriteLine("  -ProfileFile <path>   Path to custom SCons profile file " +
                          "(default: <GodotDir>/minimal_2d.py)");
        Console.WriteLine("  -DryRun               Print exact SCons commands and profile content without compiling");
        Console.WriteLine("  -Jobs <number>        Parallel build jobs count (default: CPU cores count)");
        Console.WriteLine("  -Help                 Display this help message");
    }

    private enum TargetPlatform
    {
        All,
        Web,
        Windows
    }

    private sealed class BuildOptions
    {
        public required string GodotDirectory { get; init; }
        public required TargetPlatform Platform { get; init; }
        public required string Architecture { get; init; }
        public required string ProfileFilePath { get; init; }
        public required int Jobs { get; init; }
        public required bool DryRun { get; init; }
    }

    private sealed record BuildCommand(
        string PlatformName,
        IReadOnlyList<string> Arguments,
        string DisplayCommand);
}
