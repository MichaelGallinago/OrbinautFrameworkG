#:property TargetFramework=net10.0
#:property Nullable=enable
#:property TreatWarningsAsErrors=true
#:property PublishAot=false

using System.Globalization;
using System.Security.Cryptography;
using System.Text;

return SpriteDuplicatesTool.Run(args);

public static class SpriteDuplicatesTool
{
    private const string SpritesRelativePath = "OrbinautFrameworkG/Assets/Sprites";
    private static readonly Encoding Utf8NoBom = new UTF8Encoding(false);

    public static int Run(string[] args)
    {
        string root = SpriteAssetHelper.FindRepositoryRoot(Environment.CurrentDirectory);
        string godotRoot = Path.Combine(root, "OrbinautFrameworkG");
        string spritesRoot = Path.Combine(root, SpritesRelativePath);

        if (!Directory.Exists(spritesRoot))
        {
            Console.Error.WriteLine($"[SpriteDuplicates] Error: Sprites directory not found: {spritesRoot}");
            return 1;
        }

        if (args.Length == 0 || (args.Length == 1 && args[0].Equals("-Verify", StringComparison.OrdinalIgnoreCase)))
            return Verify(spritesRoot);

        if (args.Length == 1 && args[0].Equals("-Fix", StringComparison.OrdinalIgnoreCase))
            return Fix(spritesRoot);

        if (args.Length >= 3 && args[0].Equals("-AssignGroup", StringComparison.OrdinalIgnoreCase))
            return AssignGroup(godotRoot, spritesRoot, args[1], args.AsSpan(2));

        PrintUsage();
        return 2;
    }

    private static void PrintUsage()
    {
        Console.Error.WriteLine("Usage:");
        Console.Error.WriteLine("  dotnet run --file Utils/AssetPipeline/check-sprite-duplicates.cs -- [-Verify]");
        Console.Error.WriteLine("  dotnet run --file Utils/AssetPipeline/check-sprite-duplicates.cs -- -Fix");
        Console.Error.WriteLine("  dotnet run --file Utils/AssetPipeline/check-sprite-duplicates.cs -- -AssignGroup <res://...png> <pattern1> [pattern2 ...]");
    }

    private static int Verify(string spritesRoot)
    {
        var hasErrors = false;
        var spriteCount = 0;
        var atlasGroups = new Dictionary<string, List<(string Label, byte[] Hash)>>(StringComparer.Ordinal);

        foreach (string dir in SpriteAssetHelper.GetSortedSpriteDirs(spritesRoot))
        {
            string spriteName = Path.GetFileName(dir);
            string[] frameFiles = SpriteAssetHelper.GetSortedFrameFiles(dir);
            if (frameFiles.Length == 0)
                continue;

            spriteCount++;
            string tresPath = Path.Combine(dir, "sprite_frames.tres");
            bool usesCustomAtlasSubResource = SpriteTresHelper.UsesCustomAtlasSubResource(tresPath);

            if (!usesCustomAtlasSubResource)
            {
                if (CheckWithinSpriteDuplicates(spriteName, frameFiles))
                    hasErrors = true;

                if (File.Exists(tresPath) && CheckUnreferencedFrames(spriteName, tresPath, frameFiles))
                    hasErrors = true;
            }

            if (CheckImportConsistency(spriteName, frameFiles, out string? atlasFile))
                hasErrors = true;

            if (!usesCustomAtlasSubResource && atlasFile is not null)
                CollectAtlasHashes(spriteName, frameFiles, atlasFile, atlasGroups);
        }

        ReportCrossSpriteAtlasDuplicates(atlasGroups);

        if (hasErrors)
        {
            Console.Error.WriteLine("[SpriteDuplicates] Verification failed.");
            return 1;
        }

        Console.WriteLine($"[SpriteDuplicates] Verified {spriteCount} sprite(s), no issues found.");
        return 0;
    }

    private static bool CheckWithinSpriteDuplicates(string spriteName, string[] frameFiles)
    {
        var seenByHash = new Dictionary<string, string>(StringComparer.Ordinal);
        var found = false;

        foreach (string path in frameFiles)
        {
            string fileName = Path.GetFileName(path);
            string key = Convert.ToHexString(SpriteAssetHelper.ComputeSha256(path));
            if (seenByHash.TryGetValue(key, out string? canonical))
            {
                Console.Error.WriteLine(
                    $"[SpriteDuplicates] Duplicate frame: {spriteName}/{fileName} matches {spriteName}/{canonical}");
                found = true;
                continue;
            }

            seenByHash[key] = fileName;
        }

        return found;
    }

    private static bool CheckUnreferencedFrames(string spriteName, string tresPath, string[] frameFiles)
    {
        string content = File.ReadAllText(tresPath);
        List<SpriteTresHelper.ExtResourceEntry> entries = SpriteTresHelper.ParseFrameExtResources(content);
        var usedIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (SpriteTresHelper.ExtResourceEntry entry in entries)
            if (content.Contains($"ExtResource(\"{entry.Id}\")", StringComparison.Ordinal))
                usedIds.Add(entry.FrameFileName);

        var found = false;
        foreach (string path in frameFiles)
        {
            string fileName = Path.GetFileName(path);
            if (usedIds.Contains(fileName)) continue;

            Console.Error.WriteLine($"[SpriteDuplicates] Unreferenced frame: {spriteName}/{fileName} is not used by sprite_frames.tres");
            found = true;
        }

        return found;
    }

    private static bool CheckImportConsistency(string spriteName, string[] frameFiles, out string? folderAtlasFile)
    {
        folderAtlasFile = null;
        string? firstImporter = null;
        string? firstAtlas = null;
        var mismatch = false;

        foreach (string framePath in frameFiles)
        {
            string importPath = framePath + ".import";
            if (!File.Exists(importPath))
                continue;

            (string? importer, string? atlasFile) = SpriteAssetHelper.ReadImportSummary(File.ReadAllText(importPath));
            if (firstImporter is null)
            {
                firstImporter = importer;
                firstAtlas = atlasFile;
                continue;
            }

            if (string.Equals(firstImporter, importer, StringComparison.Ordinal) &&
                string.Equals(firstAtlas, atlasFile, StringComparison.Ordinal)) continue;
            Console.Error.WriteLine(
                $"[SpriteDuplicates] Inconsistent import: {spriteName}/{Path.GetFileName(framePath)} has importer={importer ?? "<none>"} atlas={atlasFile ?? "<none>"}");
            mismatch = true;
        }

        if (!mismatch && string.Equals(firstImporter, "texture_atlas", StringComparison.Ordinal))
            folderAtlasFile = firstAtlas;

        return mismatch;
    }

    private static void CollectAtlasHashes(
        string spriteName,
        string[] frameFiles,
        string atlasFile,
        Dictionary<string, List<(string Label, byte[] Hash)>> atlasGroups)
    {
        if (!atlasGroups.TryGetValue(atlasFile, out List<(string Label, byte[] Hash)>? list))
        {
            list = [];
            atlasGroups[atlasFile] = list;
        }

        foreach (string path in frameFiles)
        {
            byte[] hash = SpriteAssetHelper.ComputeSha256(path);
            list.Add(($"{spriteName}/{Path.GetFileName(path)}", hash));
        }
    }

    private static void ReportCrossSpriteAtlasDuplicates(
        Dictionary<string, List<(string Label, byte[] Hash)>> atlasGroups)
    {
        foreach (KeyValuePair<string, List<(string Label, byte[] Hash)>> group in atlasGroups)
        {
            var seen = new Dictionary<string, string>(StringComparer.Ordinal);
            var dupCount = 0;

            foreach ((string label, byte[] hash) in group.Value)
            {
                string key = Convert.ToHexString(hash);
                if (seen.TryGetValue(key, out string? firstLabel))
                {
                    Console.WriteLine($"[SpriteDuplicates] Cross-sprite duplicate in {group.Key}: {label} matches {firstLabel}");
                    dupCount++;
                    continue;
                }

                seen[key] = label;
            }

            if (dupCount > 0)
                Console.WriteLine($"[SpriteDuplicates] {dupCount} cross-sprite duplicate(s) in {group.Key}.");
        }
    }

    private static int Fix(string spritesRoot)
    {
        var spritesFixed = 0;
        var filesDeleted = 0;

        foreach (string dir in SpriteAssetHelper.GetSortedSpriteDirs(spritesRoot))
        {
            string tresPath = Path.Combine(dir, "sprite_frames.tres");
            if (!File.Exists(tresPath) || SpriteTresHelper.UsesCustomAtlasSubResource(tresPath))
                continue;

            string[] frameFiles = SpriteAssetHelper.GetSortedFrameFiles(dir);
            if (frameFiles.Length < 2)
                continue;

            int removed = DeduplicateSpriteDirectory(tresPath, frameFiles);
            if (removed <= 0)
                continue;

            spritesFixed++;
            filesDeleted += removed;
            Console.WriteLine($"[SpriteDuplicates] Deduplicated {Path.GetFileName(dir)}: removed {removed} duplicate frame(s).");
        }

        Console.WriteLine($"[SpriteDuplicates] Deduplication finished: updated {spritesFixed} sprite(s), removed {filesDeleted} file(s).");
        return 0;
    }

    private static int DeduplicateSpriteDirectory(string tresPath, string[] frameFiles)
    {
        string originalContent = File.ReadAllText(tresPath);
        List<SpriteTresHelper.ExtResourceEntry> entries = SpriteTresHelper.ParseFrameExtResources(originalContent);
        var entryByFile = new Dictionary<string, SpriteTresHelper.ExtResourceEntry>(StringComparer.Ordinal);
        foreach (SpriteTresHelper.ExtResourceEntry entry in entries)
            entryByFile[entry.FrameFileName] = entry;

        var canonicalByHash = new Dictionary<string, string>(StringComparer.Ordinal);
        var duplicateMapping = new Dictionary<string, string>(StringComparer.Ordinal);
        var filesToDelete = new List<string>();

        foreach (string path in frameFiles)
        {
            string fileName = Path.GetFileName(path);
            string hashKey = Convert.ToHexString(SpriteAssetHelper.ComputeSha256(path));
            if (canonicalByHash.TryGetValue(hashKey, out string? canonicalFile))
            {
                duplicateMapping[fileName] = canonicalFile;
                filesToDelete.Add(path);
                continue;
            }

            canonicalByHash[hashKey] = fileName;
        }

        var unreferencedToDelete = new List<string>();
        foreach (string path in frameFiles)
        {
            string fileName = Path.GetFileName(path);
            if (duplicateMapping.ContainsKey(fileName))
                continue;

            if (!entryByFile.TryGetValue(fileName, out SpriteTresHelper.ExtResourceEntry? entry) ||
                !originalContent.Contains($"ExtResource(\"{entry.Id}\")", StringComparison.Ordinal))
                unreferencedToDelete.Add(path);
        }

        if (filesToDelete.Count == 0 && unreferencedToDelete.Count == 0)
            return 0;

        string updatedContent = SpriteTresHelper.RewriteTresWithoutDuplicates(
            originalContent, entryByFile, duplicateMapping, unreferencedToDelete);
        File.WriteAllText(tresPath, updatedContent, Utf8NoBom);

        var deleted = 0;
        foreach (string path in filesToDelete.Concat(unreferencedToDelete))
        {
            if (File.Exists(path))
            {
                File.Delete(path);
                deleted++;
            }

            string importPath = path + ".import";
            if (File.Exists(importPath))
                File.Delete(importPath);
        }

        return deleted;
    }

    private static int AssignGroup(
        string godotRoot, string spritesRoot, string atlasResPath, ReadOnlySpan<string> patterns)
    {
        if (!atlasResPath.StartsWith("res://", StringComparison.Ordinal) ||
            !atlasResPath.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
        {
            Console.Error.WriteLine($"[SpriteDuplicates] Error: Atlas path must look like res://...png: {atlasResPath}");
            return 2;
        }

        string relativeAtlas = atlasResPath["res://".Length..].Replace('/', Path.DirectorySeparatorChar);
        string atlasDiskPath = Path.Combine(godotRoot, relativeAtlas);
        string? atlasDirectory = Path.GetDirectoryName(atlasDiskPath);

        if (!string.IsNullOrEmpty(atlasDirectory))
            Directory.CreateDirectory(atlasDirectory);
        if (!File.Exists(atlasDiskPath))
            SpriteAssetHelper.WriteMinimalTransparentPng(atlasDiskPath);

        var assignedSprites = 0;
        var assignedFrames = 0;

        foreach (string dir in SpriteAssetHelper.GetSortedSpriteDirs(spritesRoot))
        {
            string spriteName = Path.GetFileName(dir);
            if (!SpriteAssetHelper.MatchesAnyPattern(spriteName, patterns)) continue;

            if (SpriteAssetHelper.ShouldSkipAtlasAssignment(spriteName, dir))
            {
                Console.WriteLine($"[SpriteDuplicates] Skipped {spriteName}.");
                continue;
            }

            string[] frameFiles = SpriteAssetHelper.GetSortedFrameFiles(dir);
            if (frameFiles.Length == 0) continue;

            assignedSprites++;
            foreach (string framePath in frameFiles)
            {
                string frameFile = Path.GetFileName(framePath);
                string importPath = framePath + ".import";
                string? existingUid = File.Exists(importPath)
                    ? SpriteAssetHelper.ExtractUid(File.ReadAllText(importPath))
                    : null;

                string importContent =
                    SpriteAssetHelper.BuildTextureAtlasImport(spriteName, frameFile, atlasResPath, existingUid);
                File.WriteAllText(importPath, importContent, Utf8NoBom);
                assignedFrames++;
            }
        }

        Console.WriteLine($"[SpriteDuplicates] Assigned {assignedFrames} frame(s) across {assignedSprites} sprite(s) to {atlasResPath}.");
        return 0;
    }
}

internal static class SpriteTresHelper
{
    public static bool UsesCustomAtlasSubResource(string tresPath)
    {
        if (!File.Exists(tresPath)) return false;

        string content = File.ReadAllText(tresPath);
        if (!content.Contains("[sub_resource type=\"AtlasTexture\"", StringComparison.Ordinal)) return false;

        return ParseFrameExtResources(content).Count == 0;
    }

    public static List<ExtResourceEntry> ParseFrameExtResources(string content)
    {
        var entries = new List<ExtResourceEntry>();
        foreach (ReadOnlySpan<char> rawSpan in content.AsSpan().EnumerateLines())
        {
            ReadOnlySpan<char> line = rawSpan.Trim();
            if (!line.StartsWith("[ext_resource ", StringComparison.Ordinal)) continue;

            string lineStr = rawSpan.ToString();
            string? path = SpriteAssetHelper.ExtractQuotedAttribute(lineStr, " path=\"");
            string? id = SpriteAssetHelper.ExtractQuotedAttribute(lineStr, " id=\"");
            if (path is null || id is null) continue;

            string fileName = Path.GetFileName(path);
            if (!fileName.StartsWith("frame_", StringComparison.OrdinalIgnoreCase) ||
                !fileName.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) continue;

            entries.Add(new ExtResourceEntry(fileName, id, lineStr));
        }

        return entries;
    }

    public static string RewriteTresWithoutDuplicates(
        string content,
        Dictionary<string, ExtResourceEntry> entryByFile,
        Dictionary<string, string> duplicateMapping,
        List<string> unreferencedToDelete)
    {
        var removedIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (KeyValuePair<string, string> pair in duplicateMapping)
        {
            if (!entryByFile.TryGetValue(pair.Key, out ExtResourceEntry? dupEntry) ||
                !entryByFile.TryGetValue(pair.Value, out ExtResourceEntry? canonEntry)) continue;

            content = content.Replace(
                $"ExtResource(\"{dupEntry.Id}\")",
                $"ExtResource(\"{canonEntry.Id}\")",
                StringComparison.Ordinal);
            removedIds.Add(dupEntry.Id);
        }

        foreach (string unrefPath in unreferencedToDelete)
        {
            string fileName = Path.GetFileName(unrefPath);
            if (entryByFile.TryGetValue(fileName, out ExtResourceEntry? unrefEntry))
                removedIds.Add(unrefEntry.Id);
        }

        if (removedIds.Count == 0)
            return content;

        string newline = content.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        string[] lines = content.Split(["\r\n", "\n"], StringSplitOptions.None);
        var keptLines = new List<string>(lines.Length);
        var removedExtLines = 0;

        foreach (string line in lines)
        {
            if (IsRemovedExtResourceLine(line, entryByFile, removedIds))
            {
                removedExtLines++;
                continue;
            }

            keptLines.Add(line);
        }

        if (keptLines.Count > 0 && removedExtLines > 0)
            keptLines[0] = UpdateLoadSteps(keptLines[0], -removedExtLines);

        return string.Join(newline, keptLines);
    }

    private static bool IsRemovedExtResourceLine(
        string line,
        Dictionary<string, ExtResourceEntry> entries,
        HashSet<string> removedIds)
    {
        if (!line.StartsWith("[ext_resource ", StringComparison.Ordinal)) return false;

        foreach (ExtResourceEntry entry in entries.Values)
            if (removedIds.Contains(entry.Id) && line == entry.RawLine)
                return true;

        return false;
    }

    private static string UpdateLoadSteps(string headerLine, int delta)
    {
        const string marker = "load_steps=";
        int idx = headerLine.IndexOf(marker, StringComparison.Ordinal);
        if (idx < 0) return headerLine;

        int numStart = idx + marker.Length;
        int numEnd = numStart;
        while (numEnd < headerLine.Length && char.IsDigit(headerLine[numEnd]))
            numEnd++;

        if (!int.TryParse(headerLine.AsSpan(numStart, numEnd - numStart), NumberStyles.Integer,
                CultureInfo.InvariantCulture, out int current)) return headerLine;

        int updated = Math.Max(2, current + delta);
        return string.Concat(
            headerLine.AsSpan(0, numStart),
            updated.ToString(CultureInfo.InvariantCulture),
            headerLine.AsSpan(numEnd));
    }

    public sealed record ExtResourceEntry(string FrameFileName, string Id, string RawLine);
}

internal static class SpriteAssetHelper
{
    private static ReadOnlySpan<byte> MinimalTransparentPng =>
    [
        0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
        0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52,
        0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01,
        0x08, 0x06, 0x00, 0x00, 0x00, 0x1F, 0x15, 0xC4,
        0x89, 0x00, 0x00, 0x00, 0x0D, 0x49, 0x44, 0x41,
        0x54, 0x78, 0xDA, 0x63, 0x60, 0x60, 0x60, 0x60,
        0x00, 0x00, 0x00, 0x05, 0x00, 0x01, 0x87, 0x56,
        0x99, 0xC3, 0x00, 0x00, 0x00, 0x00, 0x49, 0x45,
        0x4E, 0x44, 0xAE, 0x42, 0x60, 0x82
    ];

    public static bool MatchesAnyPattern(string name, ReadOnlySpan<string> patterns)
    {
        foreach (string pattern in patterns)
            if (MatchesWildcard(name, pattern))
                return true;

        return false;
    }

    public static bool ShouldSkipAtlasAssignment(string spriteName, string dir)
    {
        if (spriteName.StartsWith("spr_pal_", StringComparison.OrdinalIgnoreCase) ||
            spriteName.StartsWith("spr_spikes_", StringComparison.OrdinalIgnoreCase) ||
            spriteName.Equals("spr_water", StringComparison.OrdinalIgnoreCase) ||
            spriteName.Equals("spr_water_alpha", StringComparison.OrdinalIgnoreCase) ||
            spriteName.Equals("spr_water_tsz", StringComparison.OrdinalIgnoreCase))
            return true;

        return SpriteTresHelper.UsesCustomAtlasSubResource(Path.Combine(dir, "sprite_frames.tres"));
    }

    public static (string? Importer, string? AtlasFile) ReadImportSummary(string content)
    {
        string? importer = null;
        string? atlasFile = null;
        foreach (ReadOnlySpan<char> rawLine in content.AsSpan().EnumerateLines())
        {
            ReadOnlySpan<char> line = rawLine.Trim();
            if (line.StartsWith("importer=\"", StringComparison.Ordinal) && line[^1] == '"')
                importer = line["importer=\"".Length..^1].ToString();
            else if (line.StartsWith("atlas_file=\"", StringComparison.Ordinal) && line[^1] == '"')
                atlasFile = line["atlas_file=\"".Length..^1].ToString();
        }

        return (importer, atlasFile);
    }

    public static string? ExtractUid(string content) => ExtractQuotedAttribute(content, "uid=\"");

    public static string? ExtractQuotedAttribute(string line, string prefix)
    {
        int start = line.IndexOf(prefix, StringComparison.Ordinal);
        if (start < 0)
            return null;

        start += prefix.Length;
        int end = line.IndexOf('"', start);
        if (end < 0)
            return null;

        string value = line[start..end];
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    public static string BuildTextureAtlasImport(
        string spriteName, string frameFile, string atlasResPath, string? existingUid)
    {
        var sb = new StringBuilder(320);
        sb.Append("[remap]\n\n");
        sb.Append("importer=\"texture_atlas\"\n");
        sb.Append("type=\"Texture2D\"\n");
        if (!string.IsNullOrEmpty(existingUid))
            sb.Append("uid=\"").Append(existingUid).Append("\"\n");
        sb.Append("group_file=\"").Append(atlasResPath).Append("\"\n\n");
        sb.Append("[deps]\n\n");
        sb.Append("source_file=\"res://Assets/Sprites/").Append(spriteName).Append('/').Append(frameFile)
            .Append("\"\n\n");
        sb.Append("[params]\n\n");
        sb.Append("atlas_file=\"").Append(atlasResPath).Append("\"\n");
        sb.Append("import_mode=0\n");
        sb.Append("crop_to_region=false\n");
        sb.Append("trim_alpha_border_from_region=false\n");
        return sb.ToString();
    }

    public static string[] GetSortedSpriteDirs(string spritesRoot)
    {
        string[] dirs = Directory.GetDirectories(spritesRoot);
        Array.Sort(dirs, StringComparer.OrdinalIgnoreCase);
        return dirs;
    }

    public static string[] GetSortedFrameFiles(string spriteDir)
    {
        string[] files = Directory.GetFiles(spriteDir, "frame_*.png");
        Array.Sort(files, CompareFramePaths);
        return files;
    }

    public static byte[] ComputeSha256(string path)
    {
        using FileStream stream = File.OpenRead(path);
        return SHA256.HashData(stream);
    }

    public static void WriteMinimalTransparentPng(string path)
    {
        using FileStream fs = File.Create(path);
        fs.Write(MinimalTransparentPng);
    }

    public static string FindRepositoryRoot(string startDirectory)
    {
        var directory = new DirectoryInfo(startDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "OrbinautFrameworkG.slnx")))
                return directory.FullName;

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException(
            "Could not find OrbinautFrameworkG.slnx in this directory or a parent directory.");
    }

    private static bool MatchesWildcard(string text, string pattern)
    {
        var ti = 0;
        var pi = 0;
        int starIdx = -1;
        var matchIdx = 0;

        while (ti < text.Length)
            if (pi < pattern.Length && (pattern[pi] == '?' ||
                                        char.ToUpperInvariant(pattern[pi]) == char.ToUpperInvariant(text[ti])))
            {
                ti++;
                pi++;
            }
            else if (pi < pattern.Length && pattern[pi] == '*')
            {
                starIdx = pi++;
                matchIdx = ti;
            }
            else if (starIdx >= 0)
            {
                pi = starIdx + 1;
                ti = ++matchIdx;
            }
            else
            {
                return false;
            }

        while (pi < pattern.Length && pattern[pi] == '*')
            pi++;

        return pi == pattern.Length;
    }

    private static int CompareFramePaths(string a, string b)
    {
        int indexA = ParseFrameNumber(Path.GetFileNameWithoutExtension(a));
        int indexB = ParseFrameNumber(Path.GetFileNameWithoutExtension(b));
        int cmp = indexA.CompareTo(indexB);
        return cmp != 0 ? cmp : StringComparer.OrdinalIgnoreCase.Compare(a, b);
    }

    private static int ParseFrameNumber(string nameWithoutExt) =>
        nameWithoutExt.StartsWith("frame_", StringComparison.OrdinalIgnoreCase) &&
        int.TryParse(nameWithoutExt.AsSpan("frame_".Length), NumberStyles.Integer, CultureInfo.InvariantCulture,
            out int idx)
            ? idx
            : int.MaxValue;
}
