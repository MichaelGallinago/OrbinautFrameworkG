using System.Globalization;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace GameObjectGenerator;

public static class GameObjectCandidateAnalyzer
{
    private const string GameObjectAttributeName = "GameObjectAttribute";
    private const string GameObjectNamespace = "Framework.GameObjects";
    private const string SolidAttributeName = "SolidAttribute";
    private const string SolidNamespace = "Framework.Objects.Solid";
    private const string CullerAttributeName = "CullerAttribute";
    private const string CullerNamespace = "Framework.Culling";
    private const string AutoAnimateAttributeName = "AutoAnimateAttribute";
    private const string AutoAnimateNamespace = "Framework.Animations";
    private const string EditorRedrawAttributeName = "EditorRedrawAttribute";
    private const string InterfaceGameObjectName = "IGameObject";

    public static CandidateResult Analyze(
        GeneratorSyntaxContext context, CancellationToken cancellationToken)
    {
        var classDecl = (ClassDeclarationSyntax)context.Node;
        ISymbol? declaredSymbol = context.SemanticModel.GetDeclaredSymbol(classDecl, cancellationToken);
        if (declaredSymbol is not INamedTypeSymbol symbol || symbol.ContainingType is not null)
            return default;

        AttributeInfo attrs = ReadAttributes(symbol);
        bool inheritsGameObject = InheritsGameObject(symbol);

        switch (attrs.HasGameObject)
        {
            case false when !inheritsGameObject:
                if (attrs.HasAutoAnimate)
                    return CandidateResult.Error(
                        DiagnosticKind.MissingAutoAnimateBase,
                        symbol.ContainingNamespace.ToDisplayString(),
                        symbol.Name,
                        classDecl.Identifier.GetLocation());
                if (attrs.HasSolid || attrs.HasCuller)
                    return CandidateResult.Error(
                        DiagnosticKind.MissingGameObject,
                        symbol.ContainingNamespace.ToDisplayString(),
                        symbol.Name,
                        classDecl.Identifier.GetLocation());
                if (attrs.HasEditorRedraw)
                {
                    if (!InheritsCanvasItem(symbol))
                        return CandidateResult.Error(
                            DiagnosticKind.InvalidEditorRedrawBase,
                            symbol.ContainingNamespace.ToDisplayString(),
                            symbol.Name,
                            classDecl.Identifier.GetLocation());

                    return new CandidateResult(
                        CandidateRole.EditorRedrawOnly,
                        VisualKind.Invalid,
                        symbol.ContainingNamespace.ToDisplayString(),
                        symbol.Name,
                        symbol.IsSealed,
                        DeclaredMembers.None,
                        0,
                        false,
                        true,
                        null,
                        false,
                        null,
                        false,
                        false,
                        0,
                        0,
                        0,
                        attrs.EditorRedrawTriggersMask,
                        DiagnosticKind.None,
                        null);
                }

                return default;
            case true:
                return BuildRootCandidate(symbol, classDecl, inheritsGameObject, attrs);
        }

        if (attrs.HasSolid && !HasSolidAncestor(symbol))
            return CandidateResult.Error(
                DiagnosticKind.MissingAncestorSolid,
                symbol.ContainingNamespace.ToDisplayString(),
                symbol.Name,
                classDecl.Identifier.GetLocation());

        if (attrs.HasAutoAnimate && GetVisualKind(symbol) != VisualKind.AnimatedSprite)
            return CandidateResult.Error(
                DiagnosticKind.MissingAutoAnimateBase,
                symbol.ContainingNamespace.ToDisplayString(),
                symbol.Name,
                classDecl.Identifier.GetLocation());

        if (!symbol.IsSealed && attrs is
                { HasSolid: false, HasCuller: false, HasAutoAnimate: false, HasEditorRedraw: false })
            return default;

        return new CandidateResult(
            CandidateRole.Derived,
            VisualKind.Node2D,
            symbol.ContainingNamespace.ToDisplayString(),
            symbol.Name,
            symbol.IsSealed,
            DeclaredMembers.None,
            ComputeActivePhasesMask(symbol),
            attrs.HasSolid,
            attrs.SolidBalance,
            attrs.SolidOffsetsLiteral,
            attrs.HasCuller,
            attrs.CullActionName,
            attrs.HasAutoAnimate,
            attrs.AutoAnimateStartPlayback,
            attrs.AutoAnimateDuration,
            attrs.AutoAnimateLoopback,
            attrs.AutoAnimateStartFrame,
            attrs.EditorRedrawTriggersMask,
            DiagnosticKind.None,
            null);
    }

    private static CandidateResult BuildRootCandidate(
        INamedTypeSymbol symbol, ClassDeclarationSyntax classDecl, bool inheritsGameObject, AttributeInfo attrs)
    {
        if (inheritsGameObject)
            return CandidateResult.Error(
                DiagnosticKind.DuplicateAttribute,
                symbol.ContainingNamespace.ToDisplayString(),
                symbol.Name,
                classDecl.Identifier.GetLocation());

        VisualKind visualKind = GetVisualKind(symbol);
        if (visualKind == VisualKind.Invalid)
            return CandidateResult.Error(
                DiagnosticKind.InvalidBase,
                symbol.ContainingNamespace.ToDisplayString(),
                symbol.Name,
                classDecl.Identifier.GetLocation());

        if (attrs.HasAutoAnimate && visualKind != VisualKind.AnimatedSprite)
            return CandidateResult.Error(
                DiagnosticKind.MissingAutoAnimateBase,
                symbol.ContainingNamespace.ToDisplayString(),
                symbol.Name,
                classDecl.Identifier.GetLocation());

        return new CandidateResult(
            CandidateRole.Root,
            visualKind,
            symbol.ContainingNamespace.ToDisplayString(),
            symbol.Name,
            symbol.IsSealed,
            GetDeclaredMembersMask(symbol),
            ComputeActivePhasesMask(symbol),
            attrs.HasSolid,
            attrs.SolidBalance,
            attrs.SolidOffsetsLiteral,
            attrs.HasCuller,
            attrs.CullActionName,
            attrs.HasAutoAnimate,
            attrs.AutoAnimateStartPlayback,
            attrs.AutoAnimateDuration,
            attrs.AutoAnimateLoopback,
            attrs.AutoAnimateStartFrame,
            attrs.EditorRedrawTriggersMask,
            DiagnosticKind.None,
            null);
    }

    private static AttributeInfo ReadAttributes(INamedTypeSymbol symbol)
    {
        var hasGameObject = false;
        var hasSolid = false;
        var solidBalance = true;
        string? solidOffsets = null;
        var hasCuller = false;
        string? cullActionName = null;
        var hasAutoAnimate = false;
        var autoAnimateStartPlayback = false;
        var autoAnimateDuration = 0;
        var autoAnimateLoopback = 0;
        var autoAnimateStartFrame = 0;
        var hasEditorRedraw = false;
        byte editorRedrawMask = 0;

        foreach (AttributeData attr in symbol.GetAttributes())
        {
            INamedTypeSymbol? cls = attr.AttributeClass;
            if (cls is null) continue;

            string ns = cls.ContainingNamespace.ToDisplayString();
            switch (cls.Name)
            {
                case GameObjectAttributeName when ns == GameObjectNamespace:
                    hasGameObject = true;
                    break;
                case SolidAttributeName when ns == SolidNamespace:
                    hasSolid = true;
                    (solidBalance, solidOffsets) = ParseSolidArguments(attr);
                    break;
                case CullerAttributeName when ns == CullerNamespace:
                    hasCuller = true;
                    cullActionName = ParseCullAction(attr);
                    break;
                case AutoAnimateAttributeName when ns == AutoAnimateNamespace:
                    hasAutoAnimate = true;
                    (autoAnimateStartPlayback, autoAnimateDuration, autoAnimateLoopback, autoAnimateStartFrame) =
                        ParseAutoAnimateArguments(attr);
                    break;
                case EditorRedrawAttributeName when ns == GameObjectNamespace:
                    hasEditorRedraw = true;
                    editorRedrawMask = ParseEditorRedrawTriggers(attr);
                    break;
            }
        }

        return new AttributeInfo(
            hasGameObject,
            hasSolid,
            solidBalance,
            solidOffsets,
            hasCuller,
            cullActionName,
            hasAutoAnimate,
            autoAnimateStartPlayback,
            autoAnimateDuration,
            autoAnimateLoopback,
            autoAnimateStartFrame,
            hasEditorRedraw,
            editorRedrawMask);
    }

    private static (bool Balance, string? OffsetsLiteral) ParseSolidArguments(AttributeData attr)
    {
        var balance = true;
        string? offsetsLiteral = null;

        if (attr.ConstructorArguments.Length > 0 && attr.ConstructorArguments[0].Value is bool b)
            balance = b;

        if (attr.ConstructorArguments.Length <= 1) return (balance, offsetsLiteral);

        TypedConstant offsetsArg = attr.ConstructorArguments[1];
        if (offsetsArg is not { IsNull: false, Kind: TypedConstantKind.Array, Values.IsEmpty: false })
            return (balance, offsetsLiteral);

        var sb = new StringBuilder(offsetsArg.Values.Length * 5);
        for (var i = 0; i < offsetsArg.Values.Length; i++)
        {
            if (i > 0) sb.Append(", ");
            var val = Convert.ToSingle(offsetsArg.Values[i].Value, CultureInfo.InvariantCulture);
            sb.Append(val.ToString("G9", CultureInfo.InvariantCulture)).Append('f');
        }

        offsetsLiteral = sb.ToString();

        return (balance, offsetsLiteral);
    }

    private static string ParseCullAction(AttributeData attr)
    {
        if (attr.ConstructorArguments.Length == 0 || attr.ConstructorArguments[0].Value is null)
            return "None";

        var raw = Convert.ToInt32(attr.ConstructorArguments[0].Value, CultureInfo.InvariantCulture);
        return raw switch
        {
            1 => "Pause",
            2 => "Reset",
            3 => "Destroy",
            _ => "None"
        };
    }

    private static (bool StartPlayback, int Duration, int Loopback, int StartFrame) ParseAutoAnimateArguments(
        AttributeData attr)
    {
        if (attr.ConstructorArguments.Length == 0)
            return (false, 0, 0, 0);

        int duration = attr.ConstructorArguments[0].Value is int d ? d : 0;
        int loopback = attr.ConstructorArguments.Length > 1 && attr.ConstructorArguments[1].Value is int l ? l : 0;
        int startFrame = attr.ConstructorArguments.Length > 2 && attr.ConstructorArguments[2].Value is int s ? s : 0;
        return (true, duration, loopback, startFrame);
    }

    private static byte ParseEditorRedrawTriggers(AttributeData attr)
    {
        if (attr.ConstructorArguments.Length == 0 || attr.ConstructorArguments[0].Value is null)
            return 1;

        return (byte)Convert.ToInt32(attr.ConstructorArguments[0].Value, CultureInfo.InvariantCulture);
    }

    private static bool HasAttributeNamed(INamedTypeSymbol symbol, string attrName, string attrNs) =>
        symbol.GetAttributes().Any(attr =>
            attr.AttributeClass is { Name: var name } cls &&
            name == attrName &&
            cls.ContainingNamespace.ToDisplayString() == attrNs);

    private static bool InheritsCanvasItem(INamedTypeSymbol symbol)
    {
        for (INamedTypeSymbol? current = symbol.BaseType; current is not null; current = current.BaseType)
            if (current.Name == "CanvasItem" && current.ContainingNamespace.ToDisplayString() == "Godot")
                return true;

        return false;
    }

    private static bool InheritsGameObject(INamedTypeSymbol symbol)
    {
        for (INamedTypeSymbol? current = symbol.BaseType; current is not null; current = current.BaseType)
            if (HasAttributeNamed(current, GameObjectAttributeName, GameObjectNamespace) ||
                ImplementsIGameObjectDirectly(current))
                return true;

        return false;
    }

    private static bool HasSolidAncestor(INamedTypeSymbol symbol)
    {
        for (INamedTypeSymbol? current = symbol.BaseType; current is not null; current = current.BaseType)
            if (HasAttributeNamed(current, SolidAttributeName, SolidNamespace))
                return true;

        return false;
    }

    private static bool ImplementsIGameObjectDirectly(INamedTypeSymbol symbol) =>
        symbol.Interfaces.Any(static i =>
            i.Name == InterfaceGameObjectName &&
            i.ContainingNamespace.ToDisplayString() is "Framework" or GameObjectNamespace);

    private static VisualKind GetVisualKind(INamedTypeSymbol symbol)
    {
        for (INamedTypeSymbol? current = symbol.BaseType; current is not null; current = current.BaseType)
        {
            if (current.ContainingNamespace.ToDisplayString() != "Godot") continue;

            switch (current.Name)
            {
                case "AnimatedSprite2D": return VisualKind.AnimatedSprite;
                case "Sprite2D": return VisualKind.Sprite;
                case "Node2D": return VisualKind.Node2D;
            }
        }

        return VisualKind.Invalid;
    }

    private static byte ComputeActivePhasesMask(INamedTypeSymbol symbol)
    {
        if (!symbol.IsSealed)
            return 31;

        byte mask = 0;
        for (INamedTypeSymbol? current = symbol; current is not null; current = current.BaseType)
        {
            if (current.ContainingNamespace.ToDisplayString() == "Godot")
                break;

            DeclaredMembers declared = GetDeclaredMembersMask(current);
            if (declared.HasFlag(DeclaredMembers.EarlyUpdatePre) ||
                HasAttributeNamed(current, SolidAttributeName, SolidNamespace))
                mask |= 1 << 0;

            if (declared.HasFlag(DeclaredMembers.EarlyUpdatePost))
                mask |= 1 << 1;

            if (declared.HasFlag(DeclaredMembers.LateUpdatePre))
                mask |= 1 << 2;

            if (declared.HasFlag(DeclaredMembers.LateUpdatePost))
                mask |= 1 << 3;

            if (declared.HasFlag(DeclaredMembers.OnRoomStart))
                mask |= 1 << 4;
        }

        return mask;
    }

    private static DeclaredMembers GetDeclaredMembersMask(INamedTypeSymbol symbol)
    {
        DeclaredMembers mask = DeclaredMembers.None;

        foreach (ISymbol member in symbol.GetMembers())
        {
            if (member.IsStatic) continue;

            if (member is IMethodSymbol { Parameters.Length: 0 } method)
                mask |= MapMethodFlag(method.Name);
        }

        return mask;
    }

    private static DeclaredMembers MapMethodFlag(string methodName) => methodName switch
    {
        "EarlyUpdatePre" => DeclaredMembers.EarlyUpdatePre,
        "EarlyUpdatePost" => DeclaredMembers.EarlyUpdatePost,
        "LateUpdatePre" => DeclaredMembers.LateUpdatePre,
        "LateUpdatePost" => DeclaredMembers.LateUpdatePost,
        "OnCulled" => DeclaredMembers.OnCulled,
        "OnRoomStart" => DeclaredMembers.OnRoomStart,
        "ReCreate" => DeclaredMembers.ReCreate,
        "SyncRenderPosition" => DeclaredMembers.SyncRenderPosition,
        "CreateAnimator" => DeclaredMembers.CreateAnimator,
        "IsDrawn" => DeclaredMembers.IsDrawn,
        "GetSpriteRect" => DeclaredMembers.GetSpriteRect,
        "GetBoundingBox" => DeclaredMembers.GetBoundingBox,
        "Destroy" => DeclaredMembers.Destroy,
        "DeactivateSelf" => DeclaredMembers.DeactivateSelf,
        "ActivateSelf" => DeclaredMembers.ActivateSelf,
        _ => DeclaredMembers.None
    };

    private readonly struct AttributeInfo(
        bool hasGameObject,
        bool hasSolid,
        bool solidBalance,
        string? solidOffsetsLiteral,
        bool hasCuller,
        string? cullActionName,
        bool hasAutoAnimate,
        bool autoAnimateStartPlayback,
        int autoAnimateDuration,
        int autoAnimateLoopback,
        int autoAnimateStartFrame,
        bool hasEditorRedraw,
        byte editorRedrawTriggersMask)
    {
        public bool HasGameObject { get; } = hasGameObject;
        public bool HasSolid { get; } = hasSolid;
        public bool SolidBalance { get; } = solidBalance;
        public string? SolidOffsetsLiteral { get; } = solidOffsetsLiteral;
        public bool HasCuller { get; } = hasCuller;
        public string? CullActionName { get; } = cullActionName;
        public bool HasAutoAnimate { get; } = hasAutoAnimate;
        public bool AutoAnimateStartPlayback { get; } = autoAnimateStartPlayback;
        public int AutoAnimateDuration { get; } = autoAnimateDuration;
        public int AutoAnimateLoopback { get; } = autoAnimateLoopback;
        public int AutoAnimateStartFrame { get; } = autoAnimateStartFrame;
        public bool HasEditorRedraw { get; } = hasEditorRedraw;
        public byte EditorRedrawTriggersMask { get; } = editorRedrawTriggersMask;
    }
}
