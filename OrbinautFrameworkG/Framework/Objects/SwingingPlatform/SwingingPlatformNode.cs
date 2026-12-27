using Framework.Animations;
using Framework.Culling;
using Framework.GameObjects;
using Framework.Objects.Solid;
using Framework.Player;
using Framework.Player.Debug;
using Framework.Rooms;
using Framework.Utilities;
using Godot;

namespace Framework.Objects.SwingingPlatform;

[Tool]
[GameObject]
[Solid]
[Culler(CullAction.Pause)]
[EditorRedraw]
public sealed partial class SwingingPlatformNode : Node2D, IDebugFramesProvider
{
    private const int ChainSize = 16;
    private const int MaxChains = 16;
    private const int DefaultChainsCount = 3;

    private readonly Vector2[] _chainPositions = new Vector2[MaxChains];

    private Vector2 _chainOffset;
    private Texture2D? _chainTexture;
    private float _distance;
    private Vector2 _pivotOffset;
    private Vector2 _pivotPosition;
    private Texture2D? _pivotTexture;
    private Vector2 _platformOffset;
    private Texture2D? _platformTexture;


    public int ActiveChainCount { get; private set; }

    public Vector2 PivotPosition => _pivotPosition;
    public ReadOnlySpan<Vector2> ChainPositions => _chainPositions.AsSpan(0, ActiveChainCount);

    [Export]
    public SpriteFrames? PlatformFrames
    {
        get;
        set
        {
            field = value;
            this.QueueRedrawInEditor();
        }
    }

    [Export]
    public SpriteFrames? PivotFrames
    {
        get;
        set
        {
            field = value;
            this.QueueRedrawInEditor();
        }
    }

    [Export]
    public SpriteFrames? ChainFrames
    {
        get;
        set
        {
            field = value;
            this.QueueRedrawInEditor();
        }
    }

    [Export]
    public SwingTheme Theme
    {
        get;
        set
        {
            field = value;
            this.QueueRedrawInEditor();
        }
    }

    [Export]
    public int Chains
    {
        get;
        set
        {
            field = value;
            this.QueueRedrawInEditor();
        }
    } = DefaultChainsCount;

    [Export]
    public float Range
    {
        get;
        set
        {
            field = value;
            this.QueueRedrawInEditor();
        }
    } = MathF.PI;

    [Export]
    public float Offset
    {
        get;
        set
        {
            field = value;
            this.QueueRedrawInEditor();
        }
    }

    public SpriteFrames? DebugFrames => PlatformFrames;

    public void OnRoomStart()
    {
        UpdateSwing();
    }

    public void ReCreate() => UpdateSwing();

    public void EarlyUpdatePost() => UpdateSwing();

    public override void _Ready()
    {
#if TOOLS
        if (Engine.IsEditorHint()) return;
#endif


        ActiveChainCount = Math.Clamp(Chains, 1, MaxChains);
        _distance = (ActiveChainCount + 0.5f) * ChainSize;

        _platformTexture = GetFirstFrame(PlatformFrames, out _platformOffset);
        _pivotTexture = GetFirstFrame(PivotFrames, out _pivotOffset);
        _chainTexture = GetFirstFrame(ChainFrames, out _chainOffset);

        UpdateSwing();
    }

    public override void _Draw()
    {
#if TOOLS
        if (Engine.IsEditorHint())
        {
            DrawEditorPreview();
            return;
        }
#endif

        if (_chainTexture is not null)
            for (var i = 0; i < ActiveChainCount; i++)
                DrawCenteredPart(_chainTexture, _chainOffset, _chainPositions[i].X, _chainPositions[i].Y);

        if (_pivotTexture is not null)
            DrawCenteredPart(_pivotTexture, _pivotOffset, _pivotPosition.X, _pivotPosition.Y);

        if (_platformTexture is not null)
            DrawCenteredPart(_platformTexture, _platformOffset, 0f, 0f);
    }

    private void UpdateSwing()
    {
        float oscillationAngle = Game.HasCurrent ? Game.Current.OscillationAngle : 0f;
        float swingAngle = MathG.Sin(oscillationAngle + Offset) * Range * 0.5f;
        (float sine, float cosine) = MathG.SinCos(swingAngle);

        float x = MathF.Round(SpawnPosition.X + sine * _distance, MidpointRounding.AwayFromZero);
        float y = MathF.Round(SpawnPosition.Y + cosine * _distance, MidpointRounding.AwayFromZero);

        Position = new Vector2(x, y);
        _pivotPosition = new Vector2(SpawnPosition.X - x, SpawnPosition.Y - y);

        for (var i = 0; i < ActiveChainCount; i++)
        {
            float link = (i + 1) * ChainSize;
            float chainX = MathF.Round(SpawnPosition.X + sine * link, MidpointRounding.AwayFromZero);
            float chainY = MathF.Round(SpawnPosition.Y + cosine * link, MidpointRounding.AwayFromZero);
            _chainPositions[i] = new Vector2(chainX - x, chainY - y);
        }

        QueueRedraw();

        if (!Room.HasCurrent) return;
        foreach (PlayerNode player in Room.Current.Players)
            Solid.Resolve(player, SolidType.Top);
    }

    private static Texture2D? GetFirstFrame(SpriteFrames? frames, out Vector2 offset)
    {
        offset = OriginSpriteFrames.GetCenterOffset(frames);
        return frames is not null &&
               frames.HasAnimation(Animator.DefaultAnimationName) &&
               frames.GetFrameCount(Animator.DefaultAnimationName) > 0
            ? frames.GetFrameTexture(Animator.DefaultAnimationName, 0)
            : null;
    }

    private void DrawCenteredPart(Texture2D texture, Vector2 offset, float x, float y)
    {
        Vector2 size = texture.GetSize();
        DrawTexture(texture, new Vector2(x - size.X * 0.5f + offset.X, y - size.Y * 0.5f + offset.Y));
    }

#if TOOLS
    private void DrawEditorPreview()
    {
        Texture2D? pivotTexture = GetFirstFrame(PivotFrames, out Vector2 pivotOffset);
        Texture2D? chainTexture = GetFirstFrame(ChainFrames, out Vector2 chainOffset);
        Texture2D? platformTexture = GetFirstFrame(PlatformFrames, out Vector2 platformOffset);

        int chainCount = Math.Clamp(Chains, 1, MaxChains);
        float distance = (chainCount + 0.5f) * ChainSize;
        float swingAngle = MathG.Sin(Offset) * Range * 0.5f;
        (float sine, float cosine) = MathG.SinCos(swingAngle);

        if (chainTexture is not null)
            for (var i = 0; i < chainCount; i++)
            {
                float link = (i + 1) * ChainSize;
                float chainX = MathF.Round(sine * link, MidpointRounding.AwayFromZero);
                float chainY = MathF.Round(cosine * link, MidpointRounding.AwayFromZero);
                DrawCenteredPart(chainTexture, chainOffset, chainX, chainY);
            }

        if (pivotTexture is not null)
            DrawCenteredPart(pivotTexture, pivotOffset, 0f, 0f);

        if (platformTexture is null) return;

        float platformX = MathF.Round(sine * distance, MidpointRounding.AwayFromZero);
        float platformY = MathF.Round(cosine * distance, MidpointRounding.AwayFromZero);
        DrawCenteredPart(platformTexture, platformOffset, platformX, platformY);
    }
#endif
}
