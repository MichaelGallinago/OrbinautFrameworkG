namespace BuildTool.Common;

public static class AudioCompressor
{
    public static int EnsureCompressed(bool skipAudio, string repoRoot, string projectDir, string stepLabel,
        string logPrefix)
    {
        if (skipAudio)
        {
            Console.WriteLine($"\n{stepLabel} Audio compression skipped (--skip-audio).");
            return 0;
        }

        ConsoleLog.Step($"\n{stepLabel} Ensuring audio assets are compressed to OGG...");
        string compressAudioScript = Path.Combine(repoRoot, "Utils", "AssetPipeline", "compress-audio.cs");
        int exitCode = ProcessRunner.RunProcess(
            "dotnet",
            ["run", "--file", compressAudioScript, "--", "-ProjectDir", projectDir],
            repoRoot);

        if (exitCode != 0) ConsoleLog.Error(logPrefix, $"Audio compression failed with exit code {exitCode}.");

        return exitCode;
    }
}
