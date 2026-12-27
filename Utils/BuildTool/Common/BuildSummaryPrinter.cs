namespace BuildTool.Common;

public static class BuildSummaryPrinter
{
    public static void Print(string outDir, string stepLabel, int? maxFiles = null)
    {
        ConsoleLog.Step($"\n{stepLabel} Verifying build...");

        var files = Directory.GetFiles(outDir, "*", SearchOption.AllDirectories)
            .Select(path => new FileInfo(path))
            .OrderByDescending(f => f.Length)
            .ToList();

        long totalBytes = files.Sum(f => f.Length);
        double totalMb = totalBytes / (1024.0 * 1024.0);

        Console.WriteLine($"\nTotal files: {files.Count}, Total size: {totalMb:F2} MB ({totalBytes:N0} bytes)\n");
        Console.WriteLine($"{"File",-60} {"Size (MB)",10}");
        Console.WriteLine(new string('-', 72));

        IEnumerable<FileInfo> displayed = maxFiles.HasValue ? files.Take(maxFiles.Value) : files;
        foreach (FileInfo file in displayed)
        {
            string relative = Path.GetRelativePath(outDir, file.FullName);
            double mb = file.Length / (1024.0 * 1024.0);
            Console.WriteLine($"{relative,-60} {mb,10:F2}");
        }

        if (maxFiles.HasValue && files.Count > maxFiles.Value)
            Console.WriteLine($"... and {files.Count - maxFiles.Value} more files.");

        Console.WriteLine(new string('-', 72));
    }
}
