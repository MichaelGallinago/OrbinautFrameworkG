namespace BuildTool.Common;

public static class UpxPacker
{
    public static void Pack(
        string? upxExe,
        bool skipUpx,
        string workingDir,
        string stepLabel,
        IReadOnlyList<UpxTarget> targets)
    {
        if (skipUpx || upxExe is null)
        {
            Console.WriteLine($"\n{stepLabel} UPX compression skipped.");
            return;
        }

        ConsoleLog.Step($"\n{stepLabel} Compressing binaries with UPX...");
        foreach (UpxTarget target in targets)
        {
            if (!File.Exists(target.FilePath)) continue;

            Console.WriteLine($"  Packing {target.Label}...");
            List<string> args = ["--best", "--lzma", .. target.ExtraArgs, target.FilePath];
            int exitCode = ProcessRunner.RunProcess(upxExe, args, workingDir);
            if (exitCode != 0)
                ConsoleLog.Warning($"  Warning: UPX packing for {target.FilePath} exited with {exitCode}.");
        }
    }

    public sealed record UpxTarget(string Label, string FilePath, params string[] ExtraArgs);
}
