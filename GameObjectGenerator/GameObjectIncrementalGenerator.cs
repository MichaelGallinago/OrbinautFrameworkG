using System.Collections.Immutable;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace GameObjectGenerator;

[Generator]
public sealed class GameObjectIncrementalGenerator : IIncrementalGenerator
{
    private static readonly DiagnosticDescriptor InvalidBaseDiagnostic = new(
        "GOBJ001",
        "Invalid [GameObject] base type",
        "Class '{0}' marked with [GameObject] must inherit from Godot.Node2D",
        "GameObjectGenerator",
        DiagnosticSeverity.Error,
        true);

    private static readonly DiagnosticDescriptor DuplicateAttributeDiagnostic = new(
        "GOBJ002",
        "Redundant [GameObject] attribute",
        "Class '{0}' already inherits from a [GameObject] type and must not declare [GameObject]",
        "GameObjectGenerator",
        DiagnosticSeverity.Error,
        true);

    private static readonly DiagnosticDescriptor MissingGameObjectDiagnostic = new(
        "GOBJ003",
        "[Solid] or [Culler] requires [GameObject]",
        "Class '{0}' uses [Solid] or [Culler] without [GameObject] or a [GameObject] base class",
        "GameObjectGenerator",
        DiagnosticSeverity.Error,
        true);

    private static readonly DiagnosticDescriptor MissingAncestorSolidDiagnostic = new(
        "GOBJ004",
        "[Solid] on derived class requires [Solid] on root [GameObject]",
        "Class '{0}' uses [Solid] but its root [GameObject] class is not marked with [Solid]",
        "GameObjectGenerator",
        DiagnosticSeverity.Error,
        true);

    private static readonly DiagnosticDescriptor MissingAutoAnimateBaseDiagnostic = new(
        "GOBJ005",
        "[AutoAnimate] requires an AnimatedSprite2D [GameObject]",
        "Class '{0}' uses [AutoAnimate] without inheriting from Godot.AnimatedSprite2D as a [GameObject]",
        "GameObjectGenerator",
        DiagnosticSeverity.Error,
        true);

    private static readonly DiagnosticDescriptor InvalidEditorRedrawBaseDiagnostic = new(
        "GOBJ006",
        "[EditorRedraw] requires CanvasItem",
        "Class '{0}' marked with [EditorRedraw] must inherit from Godot.CanvasItem",
        "GameObjectGenerator",
        DiagnosticSeverity.Error,
        true);

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        IncrementalValueProvider<ImmutableArray<CandidateResult>> candidates = context.SyntaxProvider
            .CreateSyntaxProvider(
                static (node, _) => node is ClassDeclarationSyntax c &&
                                    (c.BaseList is not null || c.AttributeLists.Count > 0),
                GameObjectCandidateAnalyzer.Analyze)
            .Where(static item => item.IsValid)
            .Collect();

        context.RegisterSourceOutput(candidates, static (spc, items) => Execute(items, spc));
    }

    private static void Execute(ImmutableArray<CandidateResult> items, SourceProductionContext context)
    {
        if (items.IsDefaultOrEmpty) return;

        var seen = new HashSet<(string Namespace, string Name)>();
        var roots = new List<CandidateResult>();
        var derived = new List<CandidateResult>();
        var editorRedrawOnly = new List<CandidateResult>();

        foreach (CandidateResult item in items)
        {
            if (item.Diagnostic != DiagnosticKind.None)
            {
                ReportDiagnostic(context, item);
                continue;
            }

            if (!seen.Add((item.Namespace, item.Name))) continue;

            switch (item.Role)
            {
                case CandidateRole.Root:
                    roots.Add(item);
                    break;
                case CandidateRole.Derived:
                    derived.Add(item);
                    break;
                case CandidateRole.EditorRedrawOnly:
                    editorRedrawOnly.Add(item);
                    break;
            }
        }

        foreach (CandidateResult root in roots)
            context.AddSource($"{root.Namespace}.{root.Name}.GameObject.g.cs",
                SourceText.From(GameObjectRootEmitter.BuildRootSource(root), Encoding.UTF8));

        foreach (CandidateResult child in derived)
            context.AddSource($"{child.Namespace}.{child.Name}.GameObject.g.cs",
                SourceText.From(GameObjectDerivedEmitter.BuildDerivedSource(child), Encoding.UTF8));

        foreach (CandidateResult redrawOnly in editorRedrawOnly)
            context.AddSource($"{redrawOnly.Namespace}.{redrawOnly.Name}.EditorRedraw.g.cs",
                SourceText.From(GameObjectRootEmitter.BuildEditorRedrawSource(redrawOnly), Encoding.UTF8));
    }

    private static void ReportDiagnostic(SourceProductionContext context, CandidateResult item)
    {
        DiagnosticDescriptor descriptor = item.Diagnostic switch
        {
            DiagnosticKind.InvalidBase => InvalidBaseDiagnostic,
            DiagnosticKind.DuplicateAttribute => DuplicateAttributeDiagnostic,
            DiagnosticKind.MissingGameObject => MissingGameObjectDiagnostic,
            DiagnosticKind.MissingAncestorSolid => MissingAncestorSolidDiagnostic,
            DiagnosticKind.MissingAutoAnimateBase => MissingAutoAnimateBaseDiagnostic,
            _ => InvalidEditorRedrawBaseDiagnostic
        };

        context.ReportDiagnostic(Diagnostic.Create(descriptor, item.ErrorLocation, item.Name));
    }
}
