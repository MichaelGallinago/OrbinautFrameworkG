using System.Collections.Immutable;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace ShaderParamGenerator;

[Generator]
public sealed partial class ShaderParamIncrementalGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        IncrementalValuesProvider<ShaderClassSpec?> shaders = context.AdditionalTextsProvider
            .Where(static file => IsShaderFile(file.Path))
            .Select(static (file, cancellationToken) => ParseShaderFile(file, cancellationToken));

        context.RegisterSourceOutput(shaders, static (spc, spec) =>
        {
            if (spec is null || spec.Parameters.Count == 0) return;

            spc.AddSource($"{spec.ClassName}.g.cs", SourceText.From(BuildSource(spec), Encoding.UTF8));
        });
    }

    [GeneratedRegex(
        @"(?:(?:global|instance)\s+)?uniform\s+(?:(?:lowp|mediump|highp)\s+)?[A-Za-z_][A-Za-z0-9_]*\s+(?<name>[A-Za-z_][A-Za-z0-9_]*)(?:\s*\[[^\]]*\])?(?<rest>[^;]*);",
        RegexOptions.CultureInvariant)]
    private static partial Regex UniformRegex();

    private static bool IsShaderFile(string path) =>
        path.EndsWith(".tres", StringComparison.OrdinalIgnoreCase)
        || path.EndsWith(".gdshader", StringComparison.OrdinalIgnoreCase);

    private static ShaderClassSpec? ParseShaderFile(AdditionalText file, CancellationToken cancellationToken)
    {
        SourceText? text = file.GetText(cancellationToken);
        if (text is null) return null;

        var content = text.ToString();
        string? shaderCode = file.Path.EndsWith(".gdshader", StringComparison.OrdinalIgnoreCase)
            ? content
            : ExtractTresShaderCode(content);

        if (string.IsNullOrWhiteSpace(shaderCode)) return null;

        string stripped = StripComments(shaderCode);
        ImmutableArray<ShaderParamSpec> parameters = ExtractParameters(stripped);
        if (parameters.IsEmpty) return null;

        string className = ToClassName(Path.GetFileNameWithoutExtension(file.Path));
        return new ShaderClassSpec(className, parameters);
    }

    private static string? ExtractTresShaderCode(string content)
    {
        int headerEnd = content.IndexOf('\n');
        string firstLine = headerEnd >= 0 ? content.Substring(0, headerEnd) : content;
        if (firstLine.IndexOf("type=\"Shader\"", StringComparison.Ordinal) < 0) return null;

        int resourceIndex = content.IndexOf("[resource]", StringComparison.Ordinal);
        int searchStart = resourceIndex >= 0 ? resourceIndex : 0;

        int codeKeyIndex = FindCodeAssignment(content, searchStart);
        if (codeKeyIndex < 0) return null;

        int quoteStart = content.IndexOf('"', codeKeyIndex);
        if (quoteStart < 0) return null;

        var sb = new StringBuilder(content.Length - quoteStart);
        for (int i = quoteStart + 1; i < content.Length; i++)
        {
            char c = content[i];
            switch (c)
            {
                case '\\' when i + 1 < content.Length:
                {
                    char next = content[++i];
                    sb.Append(next switch
                    {
                        'n' => '\n',
                        'r' => '\r',
                        't' => '\t',
                        '"' => '"',
                        '\\' => '\\',
                        _ => next
                    });
                    continue;
                }
                case '"':
                    return sb.ToString();
                default:
                    sb.Append(c);
                    break;
            }
        }

        return null;
    }

    private static int FindCodeAssignment(string content, int startIndex)
    {
        int index = startIndex;
        while (index < content.Length)
        {
            int found = content.IndexOf("code", index, StringComparison.Ordinal);
            if (found < 0) return -1;

            bool atLineStart = found == 0 || content[found - 1] is '\n' or '\r';
            if (atLineStart)
            {
                int pos = found + 4;
                while (pos < content.Length && content[pos] is ' ' or '\t') pos++;
                if (pos < content.Length && content[pos] == '=') return pos + 1;
            }

            index = found + 4;
        }

        return -1;
    }

    private static string StripComments(string code)
    {
        var sb = new StringBuilder(code.Length);
        var inString = false;

        for (var i = 0; i < code.Length; i++)
        {
            char c = code[i];

            if (inString)
            {
                sb.Append(c);
                switch (c)
                {
                    case '\\' when i + 1 < code.Length:
                        sb.Append(code[++i]);
                        continue;
                    case '"':
                        inString = false;
                        break;
                }

                continue;
            }

            switch (c)
            {
                case '"':
                    inString = true;
                    break;
                case '/' when i + 1 < code.Length:
                {
                    char next = code[i + 1];
                    switch (next)
                    {
                        case '/':
                        {
                            i += 2;
                            while (i < code.Length && code[i] != '\n') i++;
                            sb.Append('\n');
                            continue;
                        }
                        case '*':
                        {
                            i += 2;
                            while (i + 1 < code.Length && !(code[i] == '*' && code[i + 1] == '/')) i++;
                            i++;
                            sb.Append(' ');
                            continue;
                        }
                    }

                    break;
                }
            }

            sb.Append(c);
        }

        return sb.ToString();
    }

    private static ImmutableArray<ShaderParamSpec> ExtractParameters(string code)
    {
        ImmutableArray<ShaderParamSpec>.Builder builder = ImmutableArray.CreateBuilder<ShaderParamSpec>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (Match match in UniformRegex().Matches(code))
        {
            string rest = match.Groups["rest"].Value;
            if (IsBuiltInTextureHint(rest)) continue;

            string rawName = match.Groups["name"].Value;
            if (!seen.Add(rawName)) continue;

            string pascalName = ToPascalParameterName(rawName);
            builder.Add(new ShaderParamSpec(pascalName, rawName));
        }

        return builder.ToImmutable();
    }

    private static bool IsBuiltInTextureHint(string rest) =>
        rest.Contains("hint_screen_texture")
        || rest.Contains("hint_depth_texture")
        || rest.Contains("hint_normal_roughness_texture");

    private static string ToClassName(string fileNameWithoutExtension)
    {
        string pascal = ToPascalCase(fileNameWithoutExtension);
        if (string.IsNullOrEmpty(pascal)) pascal = "Shader";
        if (char.IsDigit(pascal[0])) pascal = "_" + pascal;
        return pascal + "Params";
    }

    private static string ToPascalParameterName(string rawName)
    {
        string trimmed = rawName.StartsWith("u_", StringComparison.Ordinal) && rawName.Length > 2
            ? rawName[2..]
            : rawName;

        string pascal = ToPascalCase(trimmed);
        if (string.IsNullOrEmpty(pascal)) pascal = ToPascalCase(rawName);
        if (string.IsNullOrEmpty(pascal)) pascal = "Param";
        if (char.IsDigit(pascal[0])) pascal = "_" + pascal;
        return pascal;
    }

    private static string ToPascalCase(string input)
    {
        var sb = new StringBuilder(input.Length);
        var capitalizeNext = true;

        foreach (char c in input)
        {
            if (!char.IsLetterOrDigit(c))
            {
                capitalizeNext = true;
                continue;
            }

            sb.Append(capitalizeNext ? char.ToUpperInvariant(c) : c);
            capitalizeNext = false;
        }

        return sb.ToString();
    }

    private static string BuildSource(ShaderClassSpec spec)
    {
        var sb = new StringBuilder(256 + spec.Parameters.Count * 160);
        sb.Append("""
                  // <auto-generated/>
                  #nullable enable

                  namespace Framework.Shaders;

                  public static class 
                  """);
        sb.Append(spec.ClassName).AppendLine();
        sb.AppendLine("{");

        foreach (ShaderParamSpec param in spec.Parameters)
            sb.Append("    public static readonly global::Godot.StringName ")
                .Append(param.PascalName)
                .Append(" = \"")
                .Append(param.RawName)
                .AppendLine("\";");

        sb.AppendLine("}");
        return sb.ToString();
    }

    private sealed class ShaderClassSpec(
        string className,
        ImmutableArray<ShaderParamSpec> parameters) : IEquatable<ShaderClassSpec>
    {
        private readonly ImmutableArray<ShaderParamSpec> _parameters = parameters;
        public string ClassName { get; } = className;
        public IReadOnlyList<ShaderParamSpec> Parameters => _parameters;

        public bool Equals(ShaderClassSpec? other)
        {
            if (other is null) return false;
            if (ReferenceEquals(this, other)) return true;
            if (ClassName != other.ClassName || _parameters.Length != other._parameters.Length) return false;

            for (var i = 0; i < _parameters.Length; i++)
                if (!_parameters[i].Equals(other._parameters[i]))
                    return false;

            return true;
        }

        public override bool Equals(object? obj) => Equals(obj as ShaderClassSpec);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = StringComparer.Ordinal.GetHashCode(ClassName);
                foreach (ShaderParamSpec param in _parameters)
                    hash = (hash * 397) ^ param.GetHashCode();

                return hash;
            }
        }
    }

    private readonly struct ShaderParamSpec(string pascalName, string rawName) : IEquatable<ShaderParamSpec>
    {
        public string PascalName { get; } = pascalName;
        public string RawName { get; } = rawName;

        public bool Equals(ShaderParamSpec other) => PascalName == other.PascalName && RawName == other.RawName;

        public override bool Equals(object? obj) => obj is ShaderParamSpec other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                return (StringComparer.Ordinal.GetHashCode(PascalName) * 397) ^
                       StringComparer.Ordinal.GetHashCode(RawName);
            }
        }
    }
}
