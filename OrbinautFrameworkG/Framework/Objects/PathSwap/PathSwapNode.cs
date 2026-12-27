using Framework.Animations;
using Framework.Collision;
using Framework.Culling;
using Framework.GameObjects;
using Framework.Player;
using Framework.Player.Debug;
using Framework.Player.Enums;
using Framework.Rooms;
using Framework.Utilities;
using Godot;

namespace Framework.Objects.PathSwap;

[Tool]
[GameObject]
[EditorRedraw]
public sealed partial class PathSwapNode : Node2D, IDebugFramesProvider
{
    private static readonly CollisionLayer[][] LayerData =
    [
        [CollisionLayer.PathB, CollisionLayer.PathA],
        [CollisionLayer.PathA, CollisionLayer.PathB],
        [CollisionLayer.PathA, CollisionLayer.PathA],
        [CollisionLayer.PathB, CollisionLayer.PathB]
    ];

    private PathSwapAxis _axis = PathSwapAxis.Horizontal;
    private Rect2 _cachedWorldBounds;
    private SpriteFrames? _frames;

    private Vector2 _lastBoundsPosition = new(float.NaN, float.NaN);
    private Vector2 _lastBoundsScale = new(float.NaN, float.NaN);
    private PathSwapVariant _variant = PathSwapVariant.BThenA;

    [Export] public bool GroundOnly { get; private set; }

    [Export]
    public SpriteFrames? Frames
    {
        get => _frames;
        private set
        {
            _frames = value;
            _lastBoundsPosition = new Vector2(float.NaN, float.NaN);
            this.QueueRedrawInEditor();
        }
    }

    [Export]
    public PathSwapAxis Axis
    {
        get => _axis;
        private set
        {
            _axis = value;
            this.QueueRedrawInEditor();
        }
    }

    [Export]
    public PathSwapVariant Variant
    {
        get => _variant;
        set
        {
            _variant = value;
            _lastBoundsPosition = new Vector2(float.NaN, float.NaN);
            this.QueueRedrawInEditor();
        }
    }

    public SpriteFrames? DebugFrames => Frames;

    public Rect2 GetBoundingBox()
    {
        SpriteFrames? frames = Frames;
        var frameIndex = (int)Variant;
        int maxFrames = frames?.GetFrameCount(Animator.DefaultAnimationName) ?? 0;
        frameIndex = maxFrames > 0 ? Math.Clamp(frameIndex, 0, maxFrames - 1) : 0;

        Texture2D? texture = frames?.GetFrameTexture(Animator.DefaultAnimationName, frameIndex);
        if (texture is null) return SpriteBounds.Empty(Position);

        float width = texture.GetWidth() * MathF.Abs(Scale.X);
        float height = texture.GetHeight() * MathF.Abs(Scale.Y);
        return new Rect2(Position.X - width * 0.5f, Position.Y - height * 0.5f, width, height);
    }

    public void ActivateSelf()
    {
        ActivateSelfCore();
        bool shouldBeVisible = Room.Current.GetPlayer(0) is { State: PlayerState.DebugMode };
        if (Visible == shouldBeVisible) return;

        Visible = shouldBeVisible;
        if (shouldBeVisible)
            QueueRedraw();
    }

    public void EarlyUpdatePost()
    {
        Room room = Room.Current;
        bool shouldBeVisible = room.GetPlayer(0) is { State: PlayerState.DebugMode };
        if (Visible != shouldBeVisible)
        {
            Visible = shouldBeVisible;
            if (shouldBeVisible)
                QueueRedraw();
        }

        if (room.PlayerCount == 0) return;

        Rect2 bounds = GetOrUpdateBounds();
        CollisionLayer[] layers = LayerData[Math.Clamp((int)Variant, 0, LayerData.Length - 1)];

        if (Axis == PathSwapAxis.Horizontal)
            UpdateHorizontalSwap(room, bounds, layers);
        else
            UpdateVerticalSwap(room, bounds, layers);
    }

    public override void _Draw() => TiledSpriteDrawer.DrawTiled(this, Frames, (int)Variant, Scale);

    public override void _Ready()
    {
#if TOOLS
        if (Engine.IsEditorHint()) return;
#endif

        CullAction action = Room.Current is { PlayerCount: < 2 } ? CullAction.Pause : CullAction.None;
        CreateCuller(action);
        Visible = false;
    }

    private Rect2 GetOrUpdateBounds()
    {
        Vector2 position = Position;
        Vector2 scale = Scale;
        if (position == _lastBoundsPosition && scale == _lastBoundsScale) return _cachedWorldBounds;

        _lastBoundsPosition = position;
        _lastBoundsScale = scale;
        _cachedWorldBounds = GetBoundingBox();

        return _cachedWorldBounds;
    }

    private void UpdateHorizontalSwap(Room room, Rect2 bounds, CollisionLayer[] layers)
    {
        float minX = MathF.Floor(bounds.Position.X);
        float maxX = MathF.Floor(bounds.End.X);
        float swapY = Position.Y;

        foreach (PlayerNode player in room.Players)
            ApplyHorizontalSwap(player, minX, maxX, swapY, layers);
    }

    private void ApplyHorizontalSwap(
        PlayerNode player,
        float minX,
        float maxX,
        float swapY,
        CollisionLayer[] layers)
    {
        if (player.IsControlDisabled || (!player.IsGrounded && GroundOnly)) return;

        float x = player.Position.X;
        if (x < minX || x >= maxX) return;

        float previousY = player.PreviousY;
        float y = player.Position.Y;

        if (previousY < swapY && y >= swapY)
            player.SecondaryLayer = layers[1];
        else if (previousY >= swapY && y < swapY)
            player.SecondaryLayer = layers[0];
    }

    private void UpdateVerticalSwap(Room room, Rect2 bounds, CollisionLayer[] layers)
    {
        float minY = MathF.Floor(bounds.Position.Y);
        float maxY = MathF.Floor(bounds.End.Y);
        float swapX = Position.X;

        foreach (PlayerNode player in room.Players)
            ApplyVerticalSwap(player, minY, maxY, swapX, layers);
    }

    private void ApplyVerticalSwap(
        PlayerNode player,
        float minY,
        float maxY,
        float swapX,
        CollisionLayer[] layers)
    {
        if (player.IsControlDisabled || (!player.IsGrounded && GroundOnly)) return;

        float y = player.Position.Y;
        if (y < minY || y >= maxY) return;

        float previousX = player.PreviousX;
        float x = player.Position.X;

        if (previousX < swapX && x >= swapX)
            player.SecondaryLayer = layers[1];
        else if (previousX >= swapX && x < swapX)
            player.SecondaryLayer = layers[0];
    }
}
