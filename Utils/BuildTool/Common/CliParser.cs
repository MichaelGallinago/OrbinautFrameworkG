namespace BuildTool.Common;

public static class CliParser
{
    private static readonly Dictionary<string, Action<BuildOptions>> FlagHandlers = new(StringComparer.Ordinal)
    {
        ["skipaudio"] = o => o.SkipAudio = true,
        ["skipupx"] = o => o.SkipUpx = true,
        ["useupx"] = o => o.SkipUpx = false,
        ["debug"] = o => o.DebugMode = true,
        ["dryrun"] = o => o.DryRun = true,
        ["archive7z"] = o => o.Archive7Z = true,
        ["7z"] = o => o.Archive7Z = true,
        ["skip7z"] = o => o.Archive7Z = false,
        ["archivetargz"] = o => o.ArchiveTarGz = true,
        ["targz"] = o => o.ArchiveTarGz = true,
        ["skiptargz"] = o => o.ArchiveTarGz = false,
        ["skiparchive"] = o =>
        {
            o.Archive7Z = false;
            o.ArchiveTarGz = false;
            o.SkipAllArchives = true;
        },
        ["install"] = o => o.InstallOnDevice = true,
        ["simulator"] = o => o.Simulator = true,
        ["buildipa"] = o => o.BuildIpa = true,
        ["allarchs"] = o => o.AllArchitectures = true,
        ["continueonerror"] = o => o.ContinueOnError = true
    };

    private static readonly Dictionary<string, Func<BuildOptions, string, string, bool>> ValueHandlers =
        new(StringComparer.Ordinal)
        {
            ["outdir"] = (o, v, _) =>
            {
                o.OutDir = Path.GetFullPath(v);
                return true;
            },
            ["arch"] = (o, v, _) =>
            {
                o.Architecture = v.ToLowerInvariant();
                return true;
            },
            ["godot"] = (o, v, _) =>
            {
                o.GodotPath = Path.GetFullPath(v);
                return true;
            },
            ["godotpath"] = (o, v, _) =>
            {
                o.GodotPath = Path.GetFullPath(v);
                return true;
            },
            ["upx"] = (o, v, _) =>
            {
                o.UpxPath = Path.GetFullPath(v);
                return true;
            },
            ["sevenzip"] = (o, v, _) =>
            {
                o.SevenZipPath = Path.GetFullPath(v);
                return true;
            },
            ["format"] = (o, v, _) =>
            {
                o.Format = v.ToLowerInvariant();
                return true;
            },
            ["sdkpath"] = (o, v, _) =>
            {
                o.SdkPath = Path.GetFullPath(v);
                return true;
            },
            ["sdk"] = (o, v, _) =>
            {
                o.SdkPath = Path.GetFullPath(v);
                return true;
            },
            ["ndkpath"] = (o, v, _) =>
            {
                o.NdkPath = Path.GetFullPath(v);
                return true;
            },
            ["ndk"] = (o, v, _) =>
            {
                o.NdkPath = Path.GetFullPath(v);
                return true;
            },
            ["jdkpath"] = (o, v, _) =>
            {
                o.JdkPath = Path.GetFullPath(v);
                return true;
            },
            ["jdk"] = (o, v, _) =>
            {
                o.JdkPath = Path.GetFullPath(v);
                return true;
            },
            ["keystore"] = (o, v, _) =>
            {
                o.KeystorePath = Path.GetFullPath(v);
                return true;
            },
            ["keystorepath"] = (o, v, _) =>
            {
                o.KeystorePath = Path.GetFullPath(v);
                return true;
            },
            ["bundleid"] = (o, v, _) =>
            {
                o.BundleId = v;
                return true;
            },
            ["teamid"] = (o, v, _) =>
            {
                o.TeamId = v;
                return true;
            },
            ["targets"] = (o, v, _) =>
            {
                o.TargetsFilter = v;
                return true;
            },
            ["maxpostjobs"] = (o, v, targetName) =>
            {
                if (!int.TryParse(v, out int parsed) || parsed <= 0)
                {
                    var message = $"Invalid value for -MaxPostJobs: '{v}'. Expected a positive integer.";
                    ConsoleLog.Error($"Build:{targetName}", message);
                    return false;
                }

                o.MaxPostJobs = parsed;
                return true;
            }
        };

    public static BuildOptions? Parse(string[] args, string targetName)
    {
        var options = new BuildOptions();

        for (var i = 0; i < args.Length; i++)
        {
            string arg = args[i];
            string key = NormalizeKey(arg);

            if (key is "help" or "h")
            {
                options.ShowHelp = true;
                return options;
            }

            if (FlagHandlers.TryGetValue(key, out Action<BuildOptions>? flagHandler))
            {
                flagHandler(options);
                continue;
            }

            if (ValueHandlers.TryGetValue(key, out Func<BuildOptions, string, string, bool>? valueHandler))
            {
                if (i + 1 >= args.Length)
                {
                    ConsoleLog.Error($"Build:{targetName}", $"Missing value for {arg}.");
                    return null;
                }

                if (!valueHandler(options, args[++i], targetName)) return null;

                continue;
            }

            ConsoleLog.Error($"Build:{targetName}", $"Unknown argument: {arg}");
            return null;
        }

        return options;
    }

    private static string NormalizeKey(string arg) =>
        arg.TrimStart('-').Replace("-", string.Empty, StringComparison.Ordinal).ToLowerInvariant();
}
