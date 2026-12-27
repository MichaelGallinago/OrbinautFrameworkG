#:property TargetFramework=net10.0
#:property Nullable=enable
#:property TreatWarningsAsErrors=true
#:property PublishAot=false
#:package System.CommandLine@2.0.14

using System.CommandLine;
using System.CommandLine.Parsing;
using System.Diagnostics;
using System.Globalization;
using System.Text;

return AudioCompressor.Run(args);

/// <summary>
///     Compresses project audio assets to Vorbis OGG and writes Godot resource remappings.
/// </summary>
public static class AudioCompressor
{
    private const string BgmFilePrefix = "snd_bgm_";
    private const long MinimumCompressedSfxBytes = 262_144;
    private const string RemapSection = "[remap]";

    public static int Run(string[] args)
    {
        CommandLineOptions? options = ParseArguments(args, out int exitCode);
        if (options is null) return exitCode;

        if (options.CheckOnly) return CheckTools();

        string projectDir = ResolveProjectDir(options.ProjectDir);
        string projectGodot = Path.Combine(projectDir, "project.godot");
        if (!File.Exists(projectGodot))
        {
            Console.Error.WriteLine($"[AudioCompressor] Error: Godot project file not found: {projectGodot}");
            return 1;
        }

        string outputDir = ResolveOutputDir(projectDir, options.OutputDir);
        List<string> candidates = CollectCandidates(projectDir);

        ToolInfo tool = FindEncoderTool();
        if (tool.Type == AudioEncoderType.None)
        {
            Console.WriteLine(
                "[AudioCompressor] Warning: Neither 'oggenc' nor 'ffmpeg' found in PATH. " +
                "Audio compression skipped; using original WAV files.");
            if (options.DryRun)
                PrintDryRun(projectDir, outputDir, candidates);

            return 0;
        }

        if (options.DryRun)
        {
            Console.WriteLine($"[AudioCompressor] Active encoder: '{tool.Type}' ({tool.ExecutablePath}).");
            PrintDryRun(projectDir, outputDir, candidates);
            return 0;
        }

        return ProcessFiles(projectDir, outputDir, candidates, tool);
    }

    private static CommandLineOptions? ParseArguments(string[] args, out int exitCode)
    {
        exitCode = 0;
        var checkOption = new Option<bool>("--check", "-Check")
        {
            Description = "Check encoder tools without processing."
        };
        var dryRunOption = new Option<bool>("--dry-run", "-DryRun")
        {
            Description = "Simulate operations without writing output."
        };
        var projectDirOption = new Option<string?>("--project-dir", "-ProjectDir")
        {
            Description = "Path to the Godot project directory."
        };
        var outputDirOption = new Option<string?>("--output-dir", "-OutputDir")
        {
            Description = "Output directory for compressed OGG files."
        };

        var root = new RootCommand(
            "Compresses project audio assets to Vorbis OGG and generates Godot resource remappings.")
        {
            checkOption, dryRunOption, projectDirOption, outputDirOption
        };

        ParseResult result = root.Parse(args);
        if (result.Action is not null)
        {
            exitCode = result.Invoke();
            return null;
        }

        if (result.Errors.Count > 0)
        {
            foreach (ParseError error in result.Errors)
                Console.Error.WriteLine(error.Message);

            exitCode = 1;
            return null;
        }

        return new CommandLineOptions
        {
            CheckOnly = result.GetValue(checkOption),
            DryRun = result.GetValue(dryRunOption),
            ProjectDir = result.GetValue(projectDirOption)?.Trim('"'),
            OutputDir = result.GetValue(outputDirOption)?.Trim('"')
        };
    }

    private static int CheckTools()
    {
        string? oggenc = FindInPath("oggenc");
        string? ffmpeg = FindInPath("ffmpeg");

        if (string.IsNullOrEmpty(oggenc) && string.IsNullOrEmpty(ffmpeg))
        {
            Console.WriteLine(
                "[AudioCompressor] Warning: Neither 'oggenc' nor 'ffmpeg' found in PATH. " +
                "Audio compression skipped; using original WAV files.");
            return 0;
        }

        if (!string.IsNullOrEmpty(oggenc))
            Console.WriteLine($"[AudioCompressor] Tool check: 'oggenc' found at {oggenc}.");

        if (!string.IsNullOrEmpty(ffmpeg))
            Console.WriteLine($"[AudioCompressor] Tool check: 'ffmpeg' found at {ffmpeg}.");

        string preferred = !string.IsNullOrEmpty(oggenc) ? "oggenc" : "ffmpeg";
        Console.WriteLine($"[AudioCompressor] Preferred encoder: '{preferred}'.");
        return 0;
    }

    private static ToolInfo FindEncoderTool()
    {
        string? oggenc = FindInPath("oggenc");
        if (!string.IsNullOrEmpty(oggenc)) return new ToolInfo(AudioEncoderType.OggEnc, oggenc);

        string? ffmpeg = FindInPath("ffmpeg");
        if (!string.IsNullOrEmpty(ffmpeg)) return new ToolInfo(AudioEncoderType.Ffmpeg, ffmpeg);

        return new ToolInfo(AudioEncoderType.None, string.Empty);
    }

    private static string? FindInPath(string toolName)
    {
        string? pathVariable = Environment.GetEnvironmentVariable("PATH");
        if (OperatingSystem.IsWindows())
        {
            string? userPath = Environment.GetEnvironmentVariable("PATH", EnvironmentVariableTarget.User);
            if (!string.IsNullOrWhiteSpace(userPath))
                pathVariable = string.IsNullOrWhiteSpace(pathVariable) ? userPath : $"{pathVariable};{userPath}";
        }

        if (string.IsNullOrWhiteSpace(pathVariable)) return null;

        string[] extensions = OperatingSystem.IsWindows()
            ? (Environment.GetEnvironmentVariable("PATHEXT") ?? ".EXE;.BAT;.CMD")
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            : [];

        string[] directories = pathVariable.Split(
            Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (string directory in directories)
        {
            if (!Directory.Exists(directory)) continue;

            string directPath = Path.Combine(directory, toolName);
            if (File.Exists(directPath)) return directPath;

            if (!OperatingSystem.IsWindows()) continue;

            foreach (string extension in extensions)
            {
                string pathWithExt = directPath.EndsWith(extension, StringComparison.OrdinalIgnoreCase)
                    ? directPath
                    : directPath + extension;

                if (File.Exists(pathWithExt)) return pathWithExt;
            }
        }

        return null;
    }

    private static string ResolveProjectDir(string? requestedDir)
    {
        if (!string.IsNullOrWhiteSpace(requestedDir)) return Path.GetFullPath(requestedDir);

        string current = Environment.CurrentDirectory;
        if (File.Exists(Path.Combine(current, "project.godot"))) return current;

        string repoRoot = FindRepositoryRoot(current);
        string defaultProject = Path.Combine(repoRoot, "OrbinautFrameworkG");
        return Directory.Exists(defaultProject) ? defaultProject : repoRoot;
    }

    private static string ResolveOutputDir(string projectDir, string? requestedOutputDir)
    {
        if (string.IsNullOrWhiteSpace(requestedOutputDir))
            return Path.Combine(projectDir, "Framework", "Generated", "CompressedAudio");

        return Path.IsPathRooted(requestedOutputDir)
            ? Path.GetFullPath(requestedOutputDir)
            : Path.GetFullPath(Path.Combine(projectDir, requestedOutputDir));
    }

    private static string FindRepositoryRoot(string startDirectory)
    {
        var directory = new DirectoryInfo(startDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "OrbinautFrameworkG.slnx")))
                return directory.FullName;

            directory = directory.Parent;
        }

        return startDirectory;
    }

    private static List<string> CollectCandidates(string projectDir)
    {
        var candidates = new List<string>();
        string soundsDir = Path.Combine(projectDir, "Assets", "Sounds");
        string scanDir = Directory.Exists(soundsDir) ? soundsDir : projectDir;

        foreach (string file in Directory.EnumerateFiles(scanDir, "*.wav", SearchOption.AllDirectories))
            candidates.Add(file);

        candidates.Sort(StringComparer.OrdinalIgnoreCase);
        return candidates;
    }

    private static void PrintDryRun(string projectDir, string outputDir, List<string> candidates)
    {
        Console.WriteLine($"[AudioCompressor] Dry run: {candidates.Count} file(s) matched filter.");
        foreach (string candidate in candidates)
        {
            string fileName = Path.GetFileNameWithoutExtension(candidate);
            string oggPath = Path.Combine(outputDir, fileName + ".ogg");
            string sourceResource = NormalizeResourcePath(projectDir, candidate);
            string targetResource = NormalizeResourcePath(projectDir, oggPath);
            long size = new FileInfo(candidate).Length;
            Console.WriteLine($"[AudioCompressor] Dry run: {sourceResource} -> {targetResource} ({size:N0} bytes)");
        }
    }

    private static int ProcessFiles(string projectDir, string outputDir, List<string> candidates, ToolInfo tool)
    {
        Directory.CreateDirectory(outputDir);
        var remappings = new List<(string Source, string Target)>(candidates.Count);
        var compressedCount = 0;
        var skippedCount = 0;
        long originalBytes = 0;
        long compressedBytes = 0;

        var remappingsLock = new object();
        var failureOccurred = false;

        Parallel.ForEach(candidates, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount },
            (wavPath, state) =>
            {
                if (failureOccurred)
                {
                    state.Stop();
                    return;
                }

                var wavInfo = new FileInfo(wavPath);
                Interlocked.Add(ref originalBytes, wavInfo.Length);

                string baseName = Path.GetFileNameWithoutExtension(wavPath);
                string oggPath = Path.Combine(outputDir, baseName + ".ogg");
                string importFile = oggPath + ".import";

                if (!ShouldCompress(baseName, wavInfo.Length))
                {
                    DeleteIfExists(wavPath + ".remap");
                    DeleteIfExists(oggPath);
                    DeleteIfExists(importFile);
                    Interlocked.Increment(ref skippedCount);
                    Interlocked.Add(ref compressedBytes, wavInfo.Length);
                    return;
                }

                var oggInfo = new FileInfo(oggPath);
                AudioLoopInfo? loopInfo = TryReadImportLoop(wavPath);
                bool isImportValid = loopInfo is null || IsImportLoopConfigured(importFile, loopInfo.Value.Begin);

                bool isUpToDate = oggInfo.Exists &&
                                  oggInfo.Length > 0 &&
                                  oggInfo.LastWriteTimeUtc >= wavInfo.LastWriteTimeUtc &&
                                  isImportValid;

                if (isUpToDate)
                {
                    Interlocked.Increment(ref skippedCount);
                    Interlocked.Add(ref compressedBytes, oggInfo.Length);
                }
                else
                {
                    string inputForEncoder = wavPath;
                    string? tempTrimmedFile = null;

                    if (loopInfo is { EndSamples: > 0 } loopWithEnd)
                    {
                        tempTrimmedFile = CreateTrimmedWav(wavPath, loopWithEnd.EndSamples);
                        if (tempTrimmedFile is not null)
                            inputForEncoder = tempTrimmedFile;
                    }

                    bool success;
                    try
                    {
                        success = RunEncoder(tool, inputForEncoder, oggPath);
                    }
                    finally
                    {
                        if (tempTrimmedFile is not null && File.Exists(tempTrimmedFile))
                            try
                            {
                                File.Delete(tempTrimmedFile);
                            }
                            catch (Exception exception)
                            {
                                _ = exception;
                            }
                    }

                    if (!success)
                    {
                        Console.Error.WriteLine($"[AudioCompressor] Error: Compression failed for: {wavPath}");
                        if (File.Exists(oggPath))
                            try
                            {
                                File.Delete(oggPath);
                            }
                            catch (Exception exception)
                            {
                                _ = exception;
                            }

                        failureOccurred = true;
                        state.Stop();
                        return;
                    }

                    Interlocked.Increment(ref compressedCount);
                    if (loopInfo is not null)
                        UpdateOggImport(importFile, loopInfo.Value.Begin);
                    oggInfo.Refresh();
                    Interlocked.Add(ref compressedBytes, oggInfo.Length);
                }

                string sourceResource = NormalizeResourcePath(projectDir, wavPath);
                string targetResource = NormalizeResourcePath(projectDir, oggPath);
                lock (remappingsLock)
                    remappings.Add((sourceResource, targetResource));

                string remapFilePath = wavPath + ".remap";
                File.WriteAllText(remapFilePath, $"[remap]\r\n\r\npath=\"{targetResource}\"\r\n");
            });

        if (failureOccurred) return 1;

        remappings.Sort(static (left, right) => string.CompareOrdinal(left.Source, right.Source));

        string outputOverrideFile = Path.Combine(outputDir, "override.cfg");
        WriteOverrideConfig(outputOverrideFile, remappings);

        string projectOverrideFile = Path.Combine(projectDir, "override.cfg");
        string relativeToProject = Path.GetRelativePath(projectDir, outputDir);
        bool isInsideProject =
            !relativeToProject.StartsWith("..", StringComparison.Ordinal) && !Path.IsPathRooted(relativeToProject);
        if (isInsideProject && !outputOverrideFile.Equals(projectOverrideFile, StringComparison.OrdinalIgnoreCase))
            WriteOverrideConfig(projectOverrideFile, remappings);

        double savedMb = (originalBytes - compressedBytes) / (1024.0 * 1024.0);
        Console.WriteLine(
            $"[AudioCompressor] Processed {candidates.Count} file(s): " +
            $"{compressedCount} compressed, {skippedCount} up to date. Saved {savedMb:F2} MB.");
        return 0;
    }

    private static bool ShouldCompress(string baseName, long wavLength) =>
        baseName.StartsWith(BgmFilePrefix, StringComparison.OrdinalIgnoreCase) ||
        wavLength >= MinimumCompressedSfxBytes;

    private static void DeleteIfExists(string path)
    {
        if (File.Exists(path))
            File.Delete(path);
    }

    private static bool RunEncoder(ToolInfo tool, string inputPath, string outputPath)
    {
        var startInfo = new ProcessStartInfo(tool.ExecutablePath)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        if (tool.Type == AudioEncoderType.OggEnc)
        {
            startInfo.ArgumentList.Add("-Q");
            startInfo.ArgumentList.Add("-q");
            startInfo.ArgumentList.Add("4");
            startInfo.ArgumentList.Add("-o");
            startInfo.ArgumentList.Add(outputPath);
            startInfo.ArgumentList.Add(inputPath);
        }
        else if (tool.Type == AudioEncoderType.Ffmpeg)
        {
            startInfo.ArgumentList.Add("-y");
            startInfo.ArgumentList.Add("-i");
            startInfo.ArgumentList.Add(inputPath);
            startInfo.ArgumentList.Add("-c:a");
            startInfo.ArgumentList.Add("libvorbis");
            startInfo.ArgumentList.Add("-q:a");
            startInfo.ArgumentList.Add("4");
            startInfo.ArgumentList.Add(outputPath);
        }
        else
        {
            return false;
        }

        try
        {
            using var process = Process.Start(startInfo);
            if (process is null) return false;

            Task<string> stdErrTask = process.StandardError.ReadToEndAsync();
            Task<string> stdOutTask = process.StandardOutput.ReadToEndAsync();
            process.WaitForExit();
            Task.WaitAll(stdErrTask, stdOutTask);
            return process.ExitCode == 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"[AudioCompressor] Error: Exception launching {tool.Type}: {exception.Message}");
            return false;
        }
    }

    private static void WriteOverrideConfig(string filePath, List<(string Source, string Target)> remappings)
    {
        var lines = new List<string>();
        var inRemapSection = false;

        if (File.Exists(filePath))
        {
            string[] existingLines = File.ReadAllLines(filePath);
            foreach (string line in existingLines)
            {
                string trimmed = line.Trim();
                if (trimmed.StartsWith('[') && trimmed.EndsWith(']'))
                {
                    inRemapSection = trimmed.Equals(RemapSection, StringComparison.OrdinalIgnoreCase);
                    if (!inRemapSection)
                        lines.Add(line);

                    continue;
                }

                if (!inRemapSection)
                    lines.Add(line);
            }
        }

        while (lines.Count > 0 && string.IsNullOrWhiteSpace(lines[^1]))
            lines.RemoveAt(lines.Count - 1);

        if (lines.Count > 0)
            lines.Add(string.Empty);

        lines.Add(RemapSection);
        lines.Add(string.Empty);
        foreach ((string source, string target) in remappings)
            lines.Add($"{source}=\"{target}\"");

        string content = string.Join("\r\n", lines) + "\r\n";
        File.WriteAllText(filePath, content, new UTF8Encoding(false));
    }

    private static string NormalizeResourcePath(string projectDir, string fullPath)
    {
        string relative = Path.GetRelativePath(projectDir, fullPath).Replace('\\', '/');
        return relative.StartsWith("res://", StringComparison.OrdinalIgnoreCase)
            ? relative
            : $"res://{relative}";
    }

    private static bool IsImportLoopConfigured(string importPath, float expectedBegin)
    {
        if (!File.Exists(importPath)) return false;
        string text = File.ReadAllText(importPath);
        if (!text.Contains("loop=true", StringComparison.OrdinalIgnoreCase)) return false;
        string expectedOffset = expectedBegin.ToString(CultureInfo.InvariantCulture);
        return text.Contains($"loop_offset={expectedOffset}", StringComparison.OrdinalIgnoreCase);
    }

    private static void UpdateOggImport(string importPath, float begin)
    {
        string expectedOffset = begin.ToString(CultureInfo.InvariantCulture);
        if (!File.Exists(importPath))
        {
            string newContent =
                "[remap]\r\n\r\nimporter=\"oggvorbisstr\"\r\ntype=\"AudioStreamOggVorbis\"\r\n\r\n" +
                $"[params]\r\n\r\nloop=true\r\nloop_offset={expectedOffset}\r\nbpm=0.0\r\nbeat_count=0\r\nbar_beats=4\r\n";
            File.WriteAllText(importPath, newContent);
            return;
        }

        string[] lines = File.ReadAllLines(importPath);
        var changed = false;

        for (var i = 0; i < lines.Length; i++)
        {
            string trimmed = lines[i].Trim();
            if (trimmed.Equals("loop=false", StringComparison.OrdinalIgnoreCase))
            {
                lines[i] = "loop=true";
                changed = true;
            }
            else if (trimmed.StartsWith("loop_offset=", StringComparison.OrdinalIgnoreCase) &&
                     !trimmed.Equals($"loop_offset={expectedOffset}", StringComparison.OrdinalIgnoreCase))
            {
                lines[i] = $"loop_offset={expectedOffset}";
                changed = true;
            }
        }

        if (changed)
            File.WriteAllLines(importPath, lines);
    }

    private static AudioLoopInfo? TryReadImportLoop(string wavPath)
    {
        string importPath = wavPath + ".import";
        if (!File.Exists(importPath)) return null;

        var loopMode = 0;
        var loopBegin = 0;
        int loopEnd = -1;

        foreach (string rawLine in File.ReadLines(importPath))
        {
            string line = rawLine.Trim();
            if (line.StartsWith("edit/loop_mode=", StringComparison.OrdinalIgnoreCase))
                int.TryParse(line.AsSpan("edit/loop_mode=".Length), out loopMode);
            else if (line.StartsWith("edit/loop_begin=", StringComparison.OrdinalIgnoreCase))
                int.TryParse(line.AsSpan("edit/loop_begin=".Length), out loopBegin);
            else if (line.StartsWith("edit/loop_end=", StringComparison.OrdinalIgnoreCase))
                int.TryParse(line.AsSpan("edit/loop_end=".Length), out loopEnd);
        }

        if (loopMode <= 0) return null;

        if (!TryGetWavSampleRate(wavPath, out int sampleRate) || sampleRate <= 0) return null;

        float beginSeconds = Math.Max(0, loopBegin) / (float)sampleRate;
        float endSeconds = loopEnd > 0 ? loopEnd / (float)sampleRate : 0f;

        return new AudioLoopInfo(beginSeconds, endSeconds, loopEnd > 0 ? loopEnd : 0);
    }

    private static bool TryGetWavSampleRate(string wavPath, out int sampleRate)
    {
        sampleRate = 0;
        try
        {
            using FileStream stream = File.OpenRead(wavPath);
            Span<byte> buffer = stackalloc byte[512];
            int read = stream.Read(buffer);
            if (read < 44) return false;

            if (!buffer[..4].SequenceEqual("RIFF"u8) || !buffer[8..12].SequenceEqual("WAVE"u8)) return false;

            var index = 12;
            while (index + 8 <= read)
            {
                ReadOnlySpan<byte> chunkId = buffer.Slice(index, 4);
                int chunkSize = BitConverter.ToInt32(buffer.Slice(index + 4, 4));
                if (chunkId.SequenceEqual("fmt "u8))
                {
                    if (index + 8 + 8 <= read)
                    {
                        sampleRate = BitConverter.ToInt32(buffer.Slice(index + 8 + 4, 4));
                        return sampleRate > 0;
                    }

                    break;
                }

                index += 8 + chunkSize;
            }

            return false;
        }
        catch (Exception exception)
        {
            _ = exception;
            return false;
        }
    }

    private static string? CreateTrimmedWav(string wavPath, int endSamples)
    {
        if (endSamples <= 0) return null;

        try
        {
            byte[] bytes = File.ReadAllBytes(wavPath);
            if (bytes.Length < 44) return null;

            int fmtIndex = FindChunk(bytes, "fmt "u8);
            if (fmtIndex < 0 || fmtIndex + 16 > bytes.Length) return null;

            short blockAlign = BitConverter.ToInt16(bytes, fmtIndex + 8 + 12);
            if (blockAlign <= 0) return null;

            int dataIndex = FindChunk(bytes, "data"u8);
            if (dataIndex < 0 || dataIndex + 8 > bytes.Length) return null;

            int currentDataSize = BitConverter.ToInt32(bytes, dataIndex + 4);
            int targetDataSize = endSamples * blockAlign;

            if (targetDataSize <= 0 || targetDataSize >= currentDataSize) return null;

            int headerSize = dataIndex + 8;
            int newTotalSize = headerSize + targetDataSize;
            var trimmed = new byte[newTotalSize];
            Array.Copy(bytes, 0, trimmed, 0, headerSize);
            Array.Copy(bytes, headerSize, trimmed, headerSize, targetDataSize);

            BitConverter.TryWriteBytes(trimmed.AsSpan(4, 4), newTotalSize - 8);
            BitConverter.TryWriteBytes(trimmed.AsSpan(dataIndex + 4, 4), targetDataSize);

            string tempFile = Path.Combine(Path.GetTempPath(), $"gorbinaut_trim_{Guid.NewGuid():N}.wav");
            File.WriteAllBytes(tempFile, trimmed);
            return tempFile;
        }
        catch (Exception exception)
        {
            _ = exception;
            return null;
        }
    }

    private static int FindChunk(byte[] bytes, ReadOnlySpan<byte> fourCc)
    {
        for (var i = 12; i <= bytes.Length - 8; i += 2)
            if (bytes.AsSpan(i, 4).SequenceEqual(fourCc))
                return i;

        return -1;
    }

    private enum AudioEncoderType
    {
        None,
        OggEnc,
        Ffmpeg
    }

    private readonly record struct ToolInfo(AudioEncoderType Type, string ExecutablePath);

    private readonly record struct AudioLoopInfo(float Begin, float End, int EndSamples);

    private sealed class CommandLineOptions
    {
        public bool CheckOnly { get; set; }
        public bool DryRun { get; set; }
        public string? ProjectDir { get; set; }
        public string? OutputDir { get; set; }
    }
}
