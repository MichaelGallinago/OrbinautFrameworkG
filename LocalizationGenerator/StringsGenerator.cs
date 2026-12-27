using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace LocalizationGenerator;

public static partial class StringsGenerator
{
    private const string BaseFileName = "Strings.resx";
    private const string BaseFilePrefix = "Strings.";
    private const string DefaultCulture = "en-US";
    private const string ResxExtension = ".resx";
    private const string CsvFileName = "Strings.csv";
    private const string LocFileName = "Loc.g.cs";

    private static readonly Regex CulturePattern = CulturePatternRegex();
    private static readonly Regex IdentifierPattern = IdentifierPatternRegex();

    private static readonly HashSet<string> ReservedRootMembers = new(StringComparer.Ordinal)
    {
        "Cache",
        "Count",
        "FallbackValues",
        "Get",
        "GetLocale",
        "InvalidateCache",
        "KeyCount",
        "Keys",
        "LoadTranslations",
        "Resolve",
        "SetLocale",
        "TranslationPaths"
    };

    private static readonly HashSet<string> CSharpKeywords = new(StringComparer.Ordinal)
    {
        "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked",
        "class", "const", "continue", "decimal", "default", "delegate", "do", "double", "else", "enum",
        "event", "explicit", "extern", "false", "finally", "fixed", "float", "for", "foreach", "goto",
        "if", "implicit", "in", "int", "interface", "internal", "is", "lock", "long", "namespace",
        "new", "null", "object", "operator", "out", "override", "params", "private", "protected", "public",
        "readonly", "ref", "return", "sbyte", "sealed", "short", "sizeof", "stackalloc", "static", "string",
        "struct", "switch", "this", "throw", "true", "try", "typeof", "uint", "ulong", "unchecked",
        "unsafe", "ushort", "using", "virtual", "void", "volatile", "while"
    };

    public static int Run(string stringsDirectory, string outputDirectory)
    {
        try
        {
            if (!Directory.Exists(stringsDirectory))
                throw new GeneratorException($"Strings directory not found: {stringsDirectory}.");

            string baseFile = Path.Combine(stringsDirectory, BaseFileName);
            if (!File.Exists(baseFile))
                throw new GeneratorException($"Base resource file not found: {baseFile}.");

            Dictionary<string, string> baseStrings = ParseResourceFile(baseFile);
            Dictionary<string, Dictionary<string, string>> satellites = new(StringComparer.OrdinalIgnoreCase);
            string[] satelliteFiles =
            [
                .. Directory
                    .EnumerateFiles(stringsDirectory, BaseFilePrefix + "*" + ResxExtension)
                    .OrderBy(static path => Path.GetFileName(path), StringComparer.Ordinal)
            ];

            foreach (string satelliteFile in satelliteFiles)
            {
                string fileName = Path.GetFileNameWithoutExtension(satelliteFile);
                string culture = fileName[BaseFilePrefix.Length..];
                if (!CulturePattern.IsMatch(culture))
                    throw new GeneratorException(
                        $"Not a satellite resource file (expected 'Strings.<culture>.resx'): {satelliteFile}.");

                if (string.Equals(culture, DefaultCulture, StringComparison.OrdinalIgnoreCase))
                    throw new GeneratorException(
                        $"Culture '{culture}' is already provided by the base {BaseFileName}: {satelliteFile}.");

                if (satellites.ContainsKey(culture))
                    throw new GeneratorException($"Duplicate culture '{culture}': {satelliteFile}.");

                Dictionary<string, string> entries = ParseResourceFile(satelliteFile);
                foreach (string key in entries.Keys)
                    if (!baseStrings.ContainsKey(key))
                        throw new GeneratorException(
                            $"Satellite '{culture}' defines key '{key}' that is missing from the base {BaseFileName}.");

                satellites.Add(culture, entries);
            }

            Directory.CreateDirectory(outputDirectory);
            string csvPath = Path.Combine(stringsDirectory, CsvFileName);
            string locPath = Path.Combine(outputDirectory, LocFileName);
            WriteCsv(csvPath, baseStrings, satellites);
            WriteLoc(locPath, baseStrings, satellites.Keys);
            Console.WriteLine($"[LocalizationGenerator] Wrote {csvPath} ({satellites.Count + 1} locale(s), {baseStrings.Count} keys).");
            Console.WriteLine($"[LocalizationGenerator] Wrote {locPath}.");
            return 0;
        }
        catch (GeneratorException e)
        {
            Console.Error.WriteLine($"[LocalizationGenerator] Error: {e.Message}");
            return 1;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine($"[LocalizationGenerator] Error: {e}");
            return 1;
        }
    }

    private static Dictionary<string, string> ParseResourceFile(string path)
    {
        var document = XDocument.Load(path);
        Dictionary<string, string> entries = new(StringComparer.Ordinal);
        XElement? root = document.Root;
        if (root is null) return entries;

        foreach (XElement element in root.Elements())
        {
            if (element.Name.LocalName != "data") continue;

            string? name = element.Attribute("name")?.Value;
            string? value = element.Element("value")?.Value;
            if (name is null || value is null) continue;

            if (!entries.TryAdd(name, value))
                throw new GeneratorException($"Duplicate key '{name}' in {Path.GetFileName(path)}.");
        }

        return entries;
    }

    private static void WriteCsv(
        string path,
        Dictionary<string, string> baseStrings,
        Dictionary<string, Dictionary<string, string>> satellites)
    {
        string[] cultures = [.. satellites.Keys];
        Array.Sort(cultures, StringComparer.Ordinal);
        string[] keys = [.. baseStrings.Keys];
        Array.Sort(keys, StringComparer.Ordinal);

        StringBuilder csv = new();
        csv.Append("locale,").Append(DefaultCulture);
        foreach (string culture in cultures)
            csv.Append(',').Append(culture);

        csv.Append('\n');
        foreach (string key in keys)
        {
            string baseValue = baseStrings[key];
            csv.Append(EscapedCsv(key)).Append(',').Append(EscapedCsv(baseValue));
            foreach (string culture in cultures)
            {
                string value = satellites[culture].GetValueOrDefault(key, baseValue);
                csv.Append(',').Append(EscapedCsv(value));
            }

            csv.Append('\n');
        }

        File.WriteAllText(path, csv.ToString(), new UTF8Encoding(false));
    }

    private static string EscapedCsv(string value)
    {
        foreach (char c in value)
            if (c is ',' or '"' or '\r' or '\n')
                return '"' + value.Replace("\"", "\"\"") + '"';

        return value;
    }

    private static void WriteLoc(
        string path,
        Dictionary<string, string> baseStrings,
        IEnumerable<string> satelliteCultures)
    {
        string[] keys = [.. baseStrings.Keys];
        Array.Sort(keys, StringComparer.Ordinal);
        var fallbackValues = new string[keys.Length];
        for (var i = 0; i < keys.Length; i++)
            fallbackValues[i] = baseStrings[keys[i]];

        string[] cultures = [.. satelliteCultures];
        Array.Sort(cultures, StringComparer.Ordinal);
        var translationPaths = new string[cultures.Length + 1];
        translationPaths[0] = $"res://Strings/Strings.{DefaultCulture.Replace('-', '_')}.translation";
        for (var i = 0; i < cultures.Length; i++)
            translationPaths[i + 1] = $"res://Strings/Strings.{cultures[i].Replace('-', '_')}.translation";

        LocGroup root = BuildLocTree(keys);

        StringBuilder source = new();
        source.Append("#nullable enable\n\n");
        source.Append("namespace Framework.Localization;\n\n");
        source.Append("public static partial class Loc\n");
        source.Append("{\n");
        source.Append($"    private const int KeyCount = {keys.Length};\n\n");
        EmitStringArray(source, "Keys", keys);
        source.Append('\n');
        EmitStringArray(source, "FallbackValues", fallbackValues);
        source.Append('\n');
        EmitStringArray(source, "TranslationPaths", translationPaths);
        source.Append("\n    public static int Count => KeyCount;\n\n");
        EmitLocGroup(source, root, 1);
        source.Append("}\n");
        File.WriteAllText(path, source.ToString(), new UTF8Encoding(false));
    }

    private static void EmitStringArray(StringBuilder source, string name, string[] values)
    {
        source.Append("    private static readonly string[] ").Append(name).Append(" =\n");
        source.Append("    [\n");
        for (var i = 0; i < values.Length; i++)
            source.Append("        ")
                .Append(EscapedCSharp(values[i]))
                .Append(i + 1 < values.Length ? ",\n" : "\n");
        source.Append("    ];\n");
    }

    private static LocGroup BuildLocTree(string[] keys)
    {
        LocGroup root = new();
        for (var keyIndex = 0; keyIndex < keys.Length; keyIndex++)
        {
            string key = keys[keyIndex];
            string[] segments = key.Split('.');
            LocGroup current = root;
            var enclosingName = "Loc";

            for (var i = 0; i < segments.Length; i++)
            {
                string segment = segments[i];
                ValidateIdentifierSegment(key, segment, enclosingName, i == 0);

                bool isLeaf = i + 1 == segments.Length;
                if (isLeaf)
                {
                    if (current.Groups.ContainsKey(segment))
                        throw new GeneratorException(
                            $"Localization key '{key}' collides with existing group '{segment}'.");

                    current.Leaves.Add(segment, keyIndex);
                    continue;
                }

                if (current.Leaves.ContainsKey(segment))
                    throw new GeneratorException(
                        $"Localization key '{key}' collides with existing leaf '{segment}'.");

                if (!current.Groups.TryGetValue(segment, out LocGroup? next))
                {
                    next = new LocGroup();
                    current.Groups.Add(segment, next);
                }

                current = next;
                enclosingName = segment;
            }
        }

        return root;
    }

    private static void ValidateIdentifierSegment(string key, string segment, string enclosingName, bool isRoot)
    {
        if (segment.Length == 0 || !IdentifierPattern.IsMatch(segment))
            throw new GeneratorException($"Invalid localization identifier segment '{segment}' in key '{key}'.");

        if (CSharpKeywords.Contains(segment))
            throw new GeneratorException($"Localization key '{key}' uses reserved C# keyword '{segment}'.");

        if (string.Equals(segment, enclosingName, StringComparison.Ordinal))
            throw new GeneratorException(
                $"Localization key '{key}' has segment '{segment}' matching its enclosing type.");

        if (isRoot && ReservedRootMembers.Contains(segment))
            throw new GeneratorException($"Localization key '{key}' collides with Loc member '{segment}'.");
    }

    private static void EmitLocGroup(StringBuilder source, LocGroup group, int indentLevel)
    {
        var indent = new string(' ', indentLevel * 4);
        var hasContent = false;

        foreach (KeyValuePair<string, int> leaf in group.Leaves)
        {
            source.Append(indent)
                .Append("public static string ")
                .Append(leaf.Key)
                .Append(" => Get(")
                .Append(leaf.Value)
                .Append(");\n");
            hasContent = true;
        }

        foreach (KeyValuePair<string, LocGroup> nested in group.Groups)
        {
            if (hasContent)
                source.Append('\n');

            source.Append(indent)
                .Append("public static class ")
                .Append(nested.Key)
                .Append('\n')
                .Append(indent)
                .Append("{\n");
            EmitLocGroup(source, nested.Value, indentLevel + 1);
            source.Append(indent).Append("}\n");
            hasContent = true;
        }
    }

    private static string EscapedCSharp(string value)
    {
        StringBuilder literal = new(value.Length + 2);
        literal.Append('@').Append('"');
        foreach (char c in value)
        {
            if (c == '"')
            {
                literal.Append("\"\"");
                continue;
            }

            literal.Append(c);
        }

        literal.Append('"');
        return literal.ToString();
    }

    [GeneratedRegex("^[A-Za-z]{2,8}(-[A-Za-z0-9]{2,8})*$", RegexOptions.Compiled)]
    private static partial Regex CulturePatternRegex();

    [GeneratedRegex("^[A-Za-z_][A-Za-z0-9_]*$", RegexOptions.Compiled)]
    private static partial Regex IdentifierPatternRegex();

    private sealed class LocGroup
    {
        public SortedDictionary<string, LocGroup> Groups { get; } = new(StringComparer.Ordinal);
        public SortedDictionary<string, int> Leaves { get; } = new(StringComparer.Ordinal);
    }

    private sealed class GeneratorException(string message) : Exception(message);
}
