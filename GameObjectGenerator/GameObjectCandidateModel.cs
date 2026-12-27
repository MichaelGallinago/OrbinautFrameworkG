using Microsoft.CodeAnalysis;

namespace GameObjectGenerator;

public enum CandidateRole : byte
{
    None,
    Root,
    Derived,
    EditorRedrawOnly
}

public enum VisualKind : byte
{
    Invalid,
    Node2D,
    Sprite,
    AnimatedSprite
}

public enum DiagnosticKind : byte
{
    None,
    InvalidBase,
    DuplicateAttribute,
    MissingGameObject,
    MissingAncestorSolid,
    MissingAutoAnimateBase,
    InvalidEditorRedrawBase
}

[Flags]
public enum DeclaredMembers : uint
{
    None = 0,
    EarlyUpdatePre = 1 << 0,
    EarlyUpdatePost = 1 << 1,
    LateUpdatePre = 1 << 2,
    LateUpdatePost = 1 << 3,
    OnCulled = 1 << 4,
    OnRoomStart = 1 << 5,
    ReCreate = 1 << 6,
    SyncRenderPosition = 1 << 7,
    CreateAnimator = 1 << 8,
    IsDrawn = 1 << 9,
    GetSpriteRect = 1 << 10,
    GetBoundingBox = 1 << 11,
    Destroy = 1 << 12,
    DeactivateSelf = 1 << 13,
    ActivateSelf = 1 << 14
}

public readonly struct CandidateResult : IEquatable<CandidateResult>
{
    public CandidateResult(
        CandidateRole role,
        VisualKind visualKind,
        string ns,
        string name,
        bool isSealed,
        DeclaredMembers declared,
        byte activePhasesMask,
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
        byte editorRedrawTriggersMask,
        DiagnosticKind diagnostic,
        Location? errorLocation)
    {
        Role = role;
        VisualKind = visualKind;
        Namespace = ns;
        Name = name;
        IsSealed = isSealed;
        Declared = declared;
        ActivePhasesMask = activePhasesMask;
        HasSolid = hasSolid;
        SolidBalance = solidBalance;
        SolidOffsetsLiteral = solidOffsetsLiteral;
        HasCuller = hasCuller;
        CullActionName = cullActionName;
        HasAutoAnimate = hasAutoAnimate;
        AutoAnimateStartPlayback = autoAnimateStartPlayback;
        AutoAnimateDuration = autoAnimateDuration;
        AutoAnimateLoopback = autoAnimateLoopback;
        AutoAnimateStartFrame = autoAnimateStartFrame;
        EditorRedrawTriggersMask = editorRedrawTriggersMask;
        Diagnostic = diagnostic;
        ErrorLocation = errorLocation;
    }

    public CandidateRole Role { get; }
    public VisualKind VisualKind { get; }
    public string Namespace { get; }
    public string Name { get; }
    public bool IsSealed { get; }
    public DeclaredMembers Declared { get; }
    public byte ActivePhasesMask { get; }
    public bool HasSolid { get; }
    public bool SolidBalance { get; }
    public string? SolidOffsetsLiteral { get; }
    public bool HasCuller { get; }
    public string? CullActionName { get; }
    public bool HasAutoAnimate { get; }
    public bool AutoAnimateStartPlayback { get; }
    public int AutoAnimateDuration { get; }
    public int AutoAnimateLoopback { get; }
    public int AutoAnimateStartFrame { get; }
    public byte EditorRedrawTriggersMask { get; }
    public DiagnosticKind Diagnostic { get; }
    public Location? ErrorLocation { get; }

    public bool IsValid => Role != CandidateRole.None || Diagnostic != DiagnosticKind.None;

    public static CandidateResult Error(
        DiagnosticKind kind, string ns, string name, Location location) =>
        new(CandidateRole.None, VisualKind.Invalid, ns, name,
            false,
            DeclaredMembers.None, 0, false, true,
            null, false, null, false, false, 0, 0, 0, 0, kind, location);

    public bool Equals(CandidateResult other) =>
        Role == other.Role &&
        VisualKind == other.VisualKind &&
        Namespace == other.Namespace &&
        Name == other.Name &&
        IsSealed == other.IsSealed &&
        Declared == other.Declared &&
        ActivePhasesMask == other.ActivePhasesMask &&
        HasSolid == other.HasSolid &&
        SolidBalance == other.SolidBalance &&
        SolidOffsetsLiteral == other.SolidOffsetsLiteral &&
        HasCuller == other.HasCuller &&
        CullActionName == other.CullActionName &&
        HasAutoAnimate == other.HasAutoAnimate &&
        AutoAnimateStartPlayback == other.AutoAnimateStartPlayback &&
        AutoAnimateDuration == other.AutoAnimateDuration &&
        AutoAnimateLoopback == other.AutoAnimateLoopback &&
        AutoAnimateStartFrame == other.AutoAnimateStartFrame &&
        EditorRedrawTriggersMask == other.EditorRedrawTriggersMask &&
        Diagnostic == other.Diagnostic &&
        Equals(ErrorLocation, other.ErrorLocation);

    public override bool Equals(object? obj) => obj is CandidateResult other && Equals(other);

    public override int GetHashCode()
    {
        unchecked
        {
            var hash = (int)Role;
            hash = (hash * 397) ^ (int)VisualKind;
            hash = (hash * 397) ^ StringComparer.Ordinal.GetHashCode(Namespace ?? string.Empty);
            hash = (hash * 397) ^ StringComparer.Ordinal.GetHashCode(Name ?? string.Empty);
            hash = (hash * 397) ^ IsSealed.GetHashCode();
            hash = (hash * 397) ^ (int)Declared;
            hash = (hash * 397) ^ ActivePhasesMask;
            hash = (hash * 397) ^ HasSolid.GetHashCode();
            hash = (hash * 397) ^ SolidBalance.GetHashCode();
            hash = (hash * 397) ^ StringComparer.Ordinal.GetHashCode(SolidOffsetsLiteral ?? string.Empty);
            hash = (hash * 397) ^ HasCuller.GetHashCode();
            hash = (hash * 397) ^ StringComparer.Ordinal.GetHashCode(CullActionName ?? string.Empty);
            hash = (hash * 397) ^ HasAutoAnimate.GetHashCode();
            hash = (hash * 397) ^ AutoAnimateStartPlayback.GetHashCode();
            hash = (hash * 397) ^ AutoAnimateDuration;
            hash = (hash * 397) ^ AutoAnimateLoopback;
            hash = (hash * 397) ^ AutoAnimateStartFrame;
            hash = (hash * 397) ^ EditorRedrawTriggersMask;
            hash = (hash * 397) ^ (int)Diagnostic;
            return hash;
        }
    }
}
