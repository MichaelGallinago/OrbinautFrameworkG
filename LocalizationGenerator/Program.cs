namespace LocalizationGenerator;

public static class Program
{
    public static int Main(string[] args)
    {
        string project = GetArgument(args, "--project") ?? ".";
        string strings = GetArgument(args, "--strings") ?? Path.Combine(project, "Strings");
        string output = GetArgument(args, "--out") ??
                        Path.Combine(project, "Framework", "Generated", "Localization");
        int result = StringsGenerator.Run(strings, output);
        Console.WriteLine(result == 0
            ? "[LocalizationGenerator] Localisation generation succeeded."
            : "[LocalizationGenerator] Localisation generation failed.");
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
