using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace GameObjectExportGenerator;

public static class ExportsGenerator
{
    private const string OutputFileName = "GameObjectExports.g.cs";

    public static int Run(string frameworkDirectory, string outputDirectory)
    {
        try
        {
            if (!Directory.Exists(frameworkDirectory))
                throw new GeneratorException($"Framework directory not found: {frameworkDirectory}.");

            string excludedGeneratedDirectory = Path.GetFullPath(Path.Combine(frameworkDirectory, "Generated"));
            var mergedClasses = new Dictionary<TypeKey, ClassMetadata>();

            string[] sourceFiles =
            [
                .. Directory
                    .EnumerateFiles(frameworkDirectory, "*.cs", SearchOption.AllDirectories)
                    .Where(path => !IsUnderDirectory(path, excludedGeneratedDirectory))
                    .OrderBy(static path => path, StringComparer.OrdinalIgnoreCase)
            ];

            foreach (string file in sourceFiles)
                CollectFileClasses(file, mergedClasses);

            List<ClassMetadata> targets = ValidateAndSelectTargets(mergedClasses);

            Directory.CreateDirectory(outputDirectory);
            string outputPath = Path.Combine(outputDirectory, OutputFileName);
            WriteExportsFile(outputPath, targets);
            Console.WriteLine($"[GameObjectExportGenerator] Wrote {outputPath} ({targets.Count} GameObject type(s)).");
            return 0;
        }
        catch (GeneratorException e)
        {
            Console.Error.WriteLine($"[GameObjectExportGenerator] Error: {e.Message}");
            return 1;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine($"[GameObjectExportGenerator] Error: {e}");
            return 1;
        }
    }

    private static bool IsUnderDirectory(string path, string directory)
    {
        string fullPath = Path.GetFullPath(path);
        return fullPath.StartsWith(directory + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
               string.Equals(fullPath, directory, StringComparison.OrdinalIgnoreCase);
    }

    private static void CollectFileClasses(string filePath, Dictionary<TypeKey, ClassMetadata> mergedClasses)
    {
        string sourceText = File.ReadAllText(filePath);
        SyntaxTree tree = CSharpSyntaxTree.ParseText(sourceText, path: filePath);
        CompilationUnitSyntax root = tree.GetCompilationUnitRoot();

        foreach (ClassDeclarationSyntax classDecl in root.DescendantNodes().OfType<ClassDeclarationSyntax>())
        {
            TypeKey key = BuildTypeKey(classDecl);
            if (!mergedClasses.TryGetValue(key, out ClassMetadata? metadata))
            {
                metadata = new ClassMetadata(key);
                mergedClasses.Add(key, metadata);
            }

            metadata.Merge(classDecl, filePath);
        }
    }

    private static TypeKey BuildTypeKey(ClassDeclarationSyntax classDecl)
    {
        var namespaces = new Stack<string>();
        var typeChain = new Stack<string>();

        for (SyntaxNode? current = classDecl; current is not null; current = current.Parent)
            switch (current)
            {
                case TypeDeclarationSyntax typeDecl:
                    typeChain.Push(typeDecl.Identifier.ValueText);
                    break;
                case BaseNamespaceDeclarationSyntax nsDecl:
                    namespaces.Push(nsDecl.Name.ToString());
                    break;
            }

        var ns = string.Join(".", namespaces);
        string[] types = [.. typeChain];
        return new TypeKey(ns, string.Join(".", types), types);
    }

    private static List<ClassMetadata> ValidateAndSelectTargets(Dictionary<TypeKey, ClassMetadata> mergedClasses)
    {
        var targets = new List<ClassMetadata>();

        foreach (ClassMetadata metadata in mergedClasses.Values)
        {
            if (!metadata.HasGameObjectAttribute && !(metadata.HasEditorRedraw && !metadata.HasNotification))
                continue;

            if (!metadata.AllPartial)
                throw new GeneratorException(
                    $"Class '{metadata.Key.FullName}' has [GameObject] or [EditorRedraw] and must " +
                    $"be declared partial ({string.Join(", ", metadata.Files)}).");

            targets.Add(metadata);
        }

        targets.Sort(static (a, b) =>
        {
            int nsCmp = StringComparer.Ordinal.Compare(a.Key.Namespace, b.Key.Namespace);
            return nsCmp != 0 ? nsCmp : StringComparer.Ordinal.Compare(a.Key.TypePath, b.Key.TypePath);
        });

        return targets;
    }

    private static void WriteExportsFile(string outputPath, List<ClassMetadata> targets)
    {
        var sb = new StringBuilder(1024 + targets.Count * 512);
        sb.Append("// <auto-generated/>\n");
        sb.Append("#nullable enable\n\n");
        sb.Append("using Framework.Core;\n");
        sb.Append("using Framework.GameObjects;\n");
        sb.Append("using Godot;\n");

        string? currentNamespace = null;
        foreach (ClassMetadata target in targets)
        {
            string ns = target.Key.Namespace;
            if (!string.Equals(currentNamespace, ns, StringComparison.Ordinal))
            {
                if (!string.IsNullOrEmpty(currentNamespace))
                    sb.Append("}\n");

                sb.Append('\n');
                if (!string.IsNullOrEmpty(ns))
                    sb.Append("namespace ").Append(ns).Append("\n{\n");

                currentNamespace = ns;
            }
            else
            {
                sb.Append('\n');
            }

            EmitClass(sb, target, string.IsNullOrEmpty(ns) ? 0 : 1);
        }

        if (!string.IsNullOrEmpty(currentNamespace))
            sb.Append("}\n");

        File.WriteAllText(outputPath, sb.ToString(), new UTF8Encoding(false));
    }

    private static void EmitClass(StringBuilder sb, ClassMetadata target, int baseIndentLevel)
    {
        string[] types = target.Key.TypeChain;
        for (var i = 0; i < types.Length; i++)
        {
            var indent = new string(' ', (baseIndentLevel + i) * 4);
            sb.Append(indent).Append("partial class ").Append(types[i]).Append('\n');
            sb.Append(indent).Append("{\n");
        }

        var memberIndent = new string(' ', (baseIndentLevel + types.Length) * 4);
        if (target.HasGameObjectAttribute)
        {
            sb.Append(memberIndent)
                .Append("[Export] public GameState MaxAllowedGameState { get; set; } = ")
                .Append(target.MaxAllowedGameStateExpression)
                .Append(";\n\n");
            sb.Append(memberIndent).Append("[ExportGroup(\"Bounding Box\", \"Bounds\")]\n");
            sb.Append(memberIndent)
                .Append("[Export] public BoundingBoxMode BoundsMode { get; set; } = BoundingBoxMode.Sprite;\n");
            sb.Append(memberIndent).Append("[Export] public Rect2 BoundsLocal { get; set; }\n");

            if (!target.HasEnterTree)
                sb.Append('\n').Append(memberIndent).Append("public override void _EnterTree() => EnterTreeCore();\n");

            if (!target.HasExitTree)
            {
                if (target.HasEnterTree)
                    sb.Append('\n');
                sb.Append(memberIndent).Append("public override void _ExitTree() => ExitTreeCore();\n");
            }
        }

        if (target is { HasEditorRedraw: true, HasNotification: false })
        {
            if (target.HasGameObjectAttribute)
                sb.Append('\n');
            sb.Append("#if TOOLS\n");
            sb.Append(memberIndent).Append("public override void _Notification(int what)\n");
            sb.Append(memberIndent).Append("{\n");
            sb.Append(memberIndent).Append("    base._Notification(what);\n");
            sb.Append(memberIndent).Append("    EditorNotificationCore(what);\n");
            sb.Append(memberIndent).Append("}\n");
            sb.Append("#endif\n");
        }

        for (int i = types.Length - 1; i >= 0; i--)
        {
            var indent = new string(' ', (baseIndentLevel + i) * 4);
            sb.Append(indent).Append("}\n");
        }
    }

    private static bool IsAttributeNamed(AttributeSyntax attribute, string shortName, string fullName)
    {
        string name = attribute.Name switch
        {
            SimpleNameSyntax simple => simple.Identifier.ValueText,
            QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
            AliasQualifiedNameSyntax aliased => aliased.Name.Identifier.ValueText,
            _ => string.Empty
        };

        return name == shortName || name == fullName;
    }

    private readonly record struct TypeKey(string Namespace, string TypePath, string[] TypeChain)
    {
        public string FullName => string.IsNullOrEmpty(Namespace) ? TypePath : $"{Namespace}.{TypePath}";

        public bool Equals(TypeKey other) =>
            string.Equals(Namespace, other.Namespace, StringComparison.Ordinal) &&
            string.Equals(TypePath, other.TypePath, StringComparison.Ordinal);

        public override int GetHashCode() => HashCode.Combine(
            StringComparer.Ordinal.GetHashCode(Namespace),
            StringComparer.Ordinal.GetHashCode(TypePath));
    }

    private sealed class ClassMetadata(TypeKey key)
    {
        public TypeKey Key { get; } = key;
        public bool HasGameObjectAttribute { get; private set; }
        public string MaxAllowedGameStateExpression { get; private set; } = "GameState.Normal";
        public bool HasEditorRedraw { get; private set; }
        public bool AllPartial { get; private set; } = true;
        public bool HasEnterTree { get; private set; }
        public bool HasExitTree { get; private set; }
        public bool HasNotification { get; private set; }
        public List<string> Files { get; } = [];

        public void Merge(ClassDeclarationSyntax classDecl, string filePath)
        {
            Files.Add(filePath);
            if (!classDecl.Modifiers.Any(static m => m.IsKind(SyntaxKind.PartialKeyword)))
                AllPartial = false;

            foreach (AttributeListSyntax list in classDecl.AttributeLists)
            foreach (AttributeSyntax attr in list.Attributes)
                if (IsAttributeNamed(attr, "GameObject", "GameObjectAttribute"))
                {
                    HasGameObjectAttribute = true;
                    if (attr.ArgumentList?.Arguments.Count > 0)
                        MaxAllowedGameStateExpression = attr.ArgumentList.Arguments[0].Expression.ToString();
                }
                else if (IsAttributeNamed(attr, "EditorRedraw", "EditorRedrawAttribute"))
                {
                    HasEditorRedraw = true;
                }

            foreach (MemberDeclarationSyntax member in classDecl.Members)
            {
                if (member is not MethodDeclarationSyntax method)
                    continue;

                switch (method.Identifier.ValueText)
                {
                    case "_EnterTree" when method.ParameterList.Parameters.Count == 0:
                        HasEnterTree = true;
                        break;
                    case "_ExitTree" when method.ParameterList.Parameters.Count == 0:
                        HasExitTree = true;
                        break;
                    case "_Notification" when method.ParameterList.Parameters.Count == 1:
                        HasNotification = true;
                        break;
                }
            }
        }
    }

    private sealed class GeneratorException(string message) : Exception(message);
}
