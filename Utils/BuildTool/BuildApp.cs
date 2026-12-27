using BuildTool.Common;
using BuildTool.Targets;

namespace BuildTool;

public static class BuildApp
{
    private static readonly IReadOnlyList<Func<IBuildTarget>> PlatformTargetFactories =
    [
        static () => new WindowsTarget(),
        static () => new LinuxTarget(),
        static () => new MacOsTarget(),
        static () => new AndroidTarget(),
        static () => new IosTarget(),
        static () => new WebTarget()
    ];

    public static IReadOnlyList<Func<IBuildTarget>> GetPlatformTargetFactories() => PlatformTargetFactories;

    public static int Run(string[] args)
    {
        if (args.Length == 0 || IsHelpFlag(args[0]))
        {
            PrintGlobalHelp();
            return 0;
        }

        string targetArg = args[0];
        IBuildTarget? target = ResolveTarget(targetArg);
        if (target is null)
        {
            ConsoleLog.Error("BuildTool", $"Unknown target '{targetArg}'.");
            PrintGlobalHelp();
            return 1;
        }

        BuildOptions? options = CliParser.Parse(args[1..], target.Name);
        if (options is null) return 1;

        if (options.ShowHelp)
        {
            target.PrintHelp();
            return 0;
        }

        string repoRoot = RepositoryPaths.FindRepositoryRoot(Environment.CurrentDirectory);
        return target.Execute(options, repoRoot);
    }

    private static List<IBuildTarget> CreateAllTargets()
    {
        var list = new List<IBuildTarget>(PlatformTargetFactories.Count + 1);
        list.AddRange(PlatformTargetFactories.Select(factory => factory()));

        list.Add(new ReleaseTarget(PlatformTargetFactories));
        return list;
    }

    private static IBuildTarget? ResolveTarget(string name)
    {
        foreach (IBuildTarget target in CreateAllTargets())
        {
            if (target.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) return target;

            foreach (string alias in target.Aliases)
                if (alias.Equals(name, StringComparison.OrdinalIgnoreCase))
                    return target;
        }

        return null;
    }

    private static bool IsHelpFlag(string arg) =>
        arg.Equals("-h", StringComparison.OrdinalIgnoreCase) ||
        arg.Equals("-Help", StringComparison.OrdinalIgnoreCase) ||
        arg.Equals("--help", StringComparison.OrdinalIgnoreCase);

    private static void PrintGlobalHelp()
    {
        Console.WriteLine("Usage: dotnet run --project Utils/BuildTool -- <target> [options]\n");
        Console.WriteLine("Targets:");
        foreach (IBuildTarget target in CreateAllTargets())
        {
            string aliases = target.Aliases.Count > 0
                ? $" (aliases: {string.Join(", ", target.Aliases)})"
                : string.Empty;
            Console.WriteLine($"  {target.Name,-10} {target.Description}{aliases}");
        }

        Console.WriteLine(
            "\nRun 'dotnet run --project Utils/BuildTool -- <target> -Help' for target-specific options.");
    }
}
