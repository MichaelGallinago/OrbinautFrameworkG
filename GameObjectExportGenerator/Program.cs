namespace GameObjectExportGenerator;

public static class Program
{
    public static int Main(string[] args)
    {
        string project = GetArgument(args, "--project") ?? ".";
        string framework = Path.Combine(project, "Framework");
        string output = GetArgument(args, "--out") ??
                        Path.Combine(project, "Framework", "Generated", "GameObjects");
        int result = ExportsGenerator.Run(framework, output);
        Console.WriteLine(result == 0
            ? "[GameObjectExportGenerator] GameObject export generation succeeded."
            : "[GameObjectExportGenerator] GameObject export generation failed.");
        return result;
    }

    private static string? GetArgument(string[] args, string name)
    {
        for (var i = 0; i < args.Length; i++)
        {
            string arg = args[i];
            if (arg == name) return i + 1 < args.Length ? args[i + 1] : null;

            int separator = arg.IndexOf('=', StringComparison.Ordinal);
            if (separator > 0 && arg[..separator] == name) return arg[(separator + 1)..];
        }

        return null;
    }
}
