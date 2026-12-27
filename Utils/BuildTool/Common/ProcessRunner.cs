using System.Diagnostics;

namespace BuildTool.Common;

public static class ProcessRunner
{
    public static int RunProcess(
        string fileName,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        IReadOnlyDictionary<string, string>? environmentOverrides = null)
    {
        ProcessStartInfo startInfo = CreateStartInfo(fileName, arguments, workingDirectory, environmentOverrides);
        using var process = Process.Start(startInfo);
        if (process is null) throw new InvalidOperationException($"Failed to start process: {fileName}");

        process.WaitForExit();
        return process.ExitCode;
    }

    public static bool RunProcessCaptureStdout(
        string fileName,
        IReadOnlyList<string> arguments,
        out string stdout)
    {
        stdout = string.Empty;
        try
        {
            var startInfo = new ProcessStartInfo(fileName)
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            foreach (string argument in arguments) startInfo.ArgumentList.Add(argument);

            using var process = Process.Start(startInfo);
            if (process is null) return false;

            stdout = process.StandardOutput.ReadToEnd().Trim();
            process.WaitForExit();
            return process.ExitCode == 0 && !string.IsNullOrWhiteSpace(stdout);
        }
        catch (Exception)
        {
            return false;
        }
    }

    public static int RunGodotExport(
        string godotExe,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        string targetOutputPath,
        string logPrefix,
        IReadOnlyDictionary<string, string>? environmentOverrides = null)
    {
        ProcessStartInfo startInfo = CreateStartInfo(godotExe, arguments, workingDirectory, environmentOverrides);
        startInfo.RedirectStandardOutput = true;
        startInfo.RedirectStandardError = true;

        using var process = new Process();
        process.StartInfo = startInfo;
        var exportDone = false;
        var shutdownHangDetected = false;
        DateTime? doneTimestampUtc = null;

        process.OutputDataReceived += (_, e) =>
        {
            if (e.Data is null) return;

            Console.WriteLine(e.Data);
            if (!e.Data.Contains("[ DONE ] savepack", StringComparison.Ordinal) &&
                !e.Data.Contains("[ DONE ] export", StringComparison.Ordinal))
                return;

            exportDone = true;
            doneTimestampUtc ??= DateTime.UtcNow;
        };

        process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is null) return;

            Console.Error.WriteLine(e.Data);
            if (!e.Data.Contains("export/android/shutdown_adb_on_exit", StringComparison.Ordinal)) return;

            shutdownHangDetected = true;
            doneTimestampUtc ??= DateTime.UtcNow;
        };

        if (!process.Start()) throw new InvalidOperationException($"Failed to start process: {godotExe}");

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        while (!process.WaitForExit(500))
        {
            if (!exportDone && !shutdownHangDetected) continue;

            if (!File.Exists(targetOutputPath) && !Directory.Exists(targetOutputPath)) continue;

            TimeSpan gracePeriod = shutdownHangDetected ? TimeSpan.FromSeconds(2) : TimeSpan.FromSeconds(8);
            if (!doneTimestampUtc.HasValue || DateTime.UtcNow - doneTimestampUtc.Value < gracePeriod) continue;

            ConsoleLog.Warning($"[{logPrefix}] Godot did not exit after export completed; terminating hung process.");
            try
            {
                process.Kill(false);
            }
            catch (Exception)
            {
                // Ignored
            }

            process.WaitForExit(5000);
            return 0;
        }

        process.WaitForExit(5000);
        return process.ExitCode;
    }

    private static ProcessStartInfo CreateStartInfo(
        string fileName,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        IReadOnlyDictionary<string, string>? environmentOverrides)
    {
        var startInfo = new ProcessStartInfo(fileName)
        {
            WorkingDirectory = workingDirectory,
            UseShellExecute = false
        };

        foreach (string argument in arguments) startInfo.ArgumentList.Add(argument);

        if (environmentOverrides is null) return startInfo;

        foreach ((string key, string value) in environmentOverrides) startInfo.Environment[key] = value;

        return startInfo;
    }
}
