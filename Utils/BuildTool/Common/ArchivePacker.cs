namespace BuildTool.Common;

public static class ArchivePacker
{
    public static void CreateTarGz(string outDir)
    {
        string? tarExe = ToolResolver.ResolveTar();
        if (tarExe is null)
        {
            ConsoleLog.Warning("\nWarning: tar executable not found. Skipping .tar.gz archive creation.");
            return;
        }

        ConsoleLog.Step("\nCreating .tar.gz distribution archive...");
        string outDirName =
            Path.GetFileName(outDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        string archivePath = Path.Combine(outDir, $"{outDirName}.tar.gz");
        if (File.Exists(archivePath)) File.Delete(archivePath);

        int exitCode = ProcessRunner.RunProcess(
            tarExe,
            ["-czf", archivePath, "--exclude=*.tar.gz", "--exclude=*.7z", "--exclude=*.zip", "."],
            outDir);

        if (exitCode == 0 && File.Exists(archivePath))
        {
            var info = new FileInfo(archivePath);
            ConsoleLog.Success(
                $"\nCreated tar.gz archive: {archivePath} ({info.Length / (1024.0 * 1024.0):F2} MB)");
        }
        else
        {
            ConsoleLog.Warning($"Warning: tar.gz archive creation exited with {exitCode}.");
        }
    }

    public static void Create7Z(string outDir, string? explicitSevenZipPath)
    {
        string? sevenZipExe = ToolResolver.ResolveSevenZip(explicitSevenZipPath);
        if (sevenZipExe is null)
        {
            ConsoleLog.Warning("\nWarning: 7z executable not found. Skipping 7-Zip archive creation.");
            return;
        }

        ConsoleLog.Step("\nCreating 7-Zip distribution archive...");
        string outDirName =
            Path.GetFileName(outDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        string archivePath = Path.Combine(outDir, $"{outDirName}.7z");
        if (File.Exists(archivePath)) File.Delete(archivePath);

        int exitCode = ProcessRunner.RunProcess(
            sevenZipExe,
            ["a", "-mx=9", "-mmt=on", "-xr!*.7z", "-xr!*.zip", "-xr!*.tar.gz", archivePath, "*"],
            outDir);

        if (exitCode == 0 && File.Exists(archivePath))
        {
            var info = new FileInfo(archivePath);
            double totalMb = info.Length / (1024.0 * 1024.0);
            ConsoleLog.Success(
                $"\nCreated 7-Zip archive: {archivePath} ({totalMb:F2} MB, {info.Length:N0} bytes)");
        }
        else
        {
            ConsoleLog.Warning($"Warning: 7-Zip archive creation exited with {exitCode}.");
        }
    }
}
