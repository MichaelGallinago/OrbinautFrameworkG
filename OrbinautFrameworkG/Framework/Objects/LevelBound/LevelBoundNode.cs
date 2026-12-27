using System.Runtime.CompilerServices;
using Framework.Animations;
using Framework.Camera;
using Framework.Culling;
using Framework.GameObjects;
using Framework.Player.Debug;
using Framework.Player.Enums;
using Framework.Rooms;
using Framework.Utilities;
using Godot;
using StageDirector = Framework.Rooms.StageDirectors.StageDirector;

namespace Framework.Objects.LevelBound;

[Tool]
[GameObject]
[Culler(CullAction.Pause)]
[EditorRedraw]
public sealed partial class LevelBoundNode : Node2D, IDebugFramesProvider
{
    private bool _boundsCacheValid;
    private float _cachedHalfHeight;
    private float _cachedHalfWidth;
    private float _cachedHeight;
    private Vector2 _cachedScale = Vector2.One;
    private float _cachedWidth;
    private SpriteFrames? _frames;
    private bool _hasFrameTexture;
    private bool _initialized;
    private bool _isVisible;
    private LevelBoundRange _range = LevelBoundRange.Any;
    private bool _visibilitySynced;

    [Export] public int Speed { get; set; } = 2;

    [Export]
    public SpriteFrames? Frames
    {
        get => _frames;
        private set
        {
            _frames = value;
            _boundsCacheValid = false;
            this.QueueRedrawInEditor();
        }
    }

    [Export]
    public LevelBoundRange Range
    {
        get => _range;
        private set
        {
            _range = value;
            this.QueueRedrawInEditor();
        }
    }

    public SpriteFrames? DebugFrames => Frames;

    public new Vector2 Scale
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => !EngineState.IsEditor && _boundsCacheValid ? _cachedScale : base.Scale;
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        set
        {
            base.Scale = value;
            _cachedScale = value;
            _boundsCacheValid = false;
        }
    }

    public Rect2 GetBoundingBox()
    {
        EnsureBoundsCache();
        Vector2 position = Position;
        return _hasFrameTexture
            ? new Rect2(position.X - _cachedHalfWidth, position.Y - _cachedHalfHeight, _cachedWidth, _cachedHeight)
            : SpriteBounds.Empty(position);
    }

    public void OnRoomStart() => ApplyBounds(true);

    public void ActivateSelf()
    {
        ActivateSelfCore();
        SetVisibleState(Room.Current.GetPlayer(0) is { State: PlayerState.DebugMode }, true);
    }

    public void EarlyUpdatePost()
    {
        bool shouldBeVisible = Room.Current.GetPlayer(0) is { State: PlayerState.DebugMode };
        if (!_visibilitySynced || _isVisible != shouldBeVisible)
        {
            SetVisibleState(shouldBeVisible, true);
            if (shouldBeVisible)
                QueueRedraw();
        }

        ApplyBounds();
    }

    public override void _Ready()
    {
#if TOOLS
        if (EngineState.IsEditor) return;
#endif

        if (_initialized) return;
        _initialized = true;

        SetVisibleState(false, true);
        EnsureBoundsCache();

        if (Room.Current.GetPlayer(0) is not null)
            ApplyBounds(true);
    }

    public override void _Draw()
    {
#if TOOLS
        if (EngineState.IsEditor)
        {
            DrawEditorPreview();
            return;
        }
#endif

        DrawDebugOverlay();
    }

    public void ApplyBounds(bool isRoomStart = false)
    {
        Room room = Room.Current;
        Rect2 bounds = GetBoundingBox();
        float boundsLeft = MathF.Floor(bounds.Position.X);
        float boundsRight = MathF.Floor(bounds.End.X);
        StageDirector? stage = StageDirector.Current;

        for (var i = 0; i < CullingConstants.ViewCount; i++)
        {
            View? view = room.GetView(i);
            if (view is null || !view.Visible) continue;

            ApplyBoundsToView(room, i, view, boundsLeft, boundsRight, stage, isRoomStart);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void EnsureBoundsCache()
    {
        if (!EngineState.IsEditor && _boundsCacheValid) return;

        Vector2 scale = base.Scale;
        _cachedScale = scale;

        Texture2D? texture = _frames?.GetFrameTexture(Animator.DefaultAnimationName, 0);
        if (texture is null)
        {
            _hasFrameTexture = false;
            _cachedWidth = 0f;
            _cachedHeight = 0f;
            _cachedHalfWidth = 0f;
            _cachedHalfHeight = 0f;
        }
        else
        {
            _hasFrameTexture = true;
            Vector2 size = texture.GetSize();
            _cachedWidth = size.X * MathF.Abs(scale.X);
            _cachedHeight = size.Y * MathF.Abs(scale.Y);
            _cachedHalfWidth = _cachedWidth * 0.5f;
            _cachedHalfHeight = _cachedHeight * 0.5f;
        }

        _boundsCacheValid = !EngineState.IsEditor;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void SetVisibleState(bool visible, bool force = false)
    {
        if (!force && _visibilitySynced && _isVisible == visible) return;

        _isVisible = visible;
        _visibilitySynced = true;
        Visible = visible;
    }

    private void ApplyBoundsToView(
        Room room,
        int viewIndex,
        View view,
        float boundsLeft,
        float boundsRight,
        StageDirector? stage,
        bool isRoomStart)
    {
        ViewData data = view.Data;
        int viewWidth = view.Width;
        int viewHeight = view.Height;

        var x = (int)MathF.Floor(data.RawX + viewWidth * 0.5f);
        var y = (int)MathF.Floor(data.RawY + viewHeight * 0.5f);

        if (x < boundsLeft || x >= boundsRight) return;

        var boundY = (int)MathF.Floor(Position.Y);

        switch (Range)
        {
            case LevelBoundRange.Above when y >= boundY:
            case LevelBoundRange.Below when y < boundY: return;
        }

        ApplyVerticalBound(room, viewIndex, ref data, viewHeight, boundY, stage, isRoomStart);
        view.Data = data;

        if (Speed == 0 || isRoomStart)
            view.SetCameraPosition();
    }

    private void ApplyVerticalBound(
        Room room,
        int viewIndex,
        ref ViewData data,
        int viewHeight,
        int boundY,
        StageDirector? stage,
        bool isRoomStart)
    {
        bool immediate = Speed == 0 || isRoomStart;

        if (Scale.Y >= 0f)
        {
            float bottom = MathF.Max(boundY, viewHeight);
            stage?.BottomBound[viewIndex] = bottom;
            data.BottomBoundTarget = bottom;
            if (immediate)
                data.BottomBound = bottom;
        }
        else
        {
            float top = MathF.Min(boundY, room.RoomHeight - viewHeight);
            stage?.TopBound[viewIndex] = top;
            data.TopBoundTarget = top;
            if (immediate)
                data.TopBound = top;
        }

        if (immediate)
        {
            data.CameraBoundSpeed = 0;
        }
        else
        {
            data.CameraBoundSpeed = Speed;
            stage?.CameraBoundSpeed[viewIndex] = Speed;
        }
    }

#if TOOLS
    private void DrawEditorPreview() => TiledSpriteDrawer.DrawTiled(this, Frames, 0, Scale);
#endif

    private void DrawDebugOverlay()
    {
        const float halfWidth = 24f;
        const float boxSpan = 5000f;

        float top;
        float height;

        bool flip = Scale.Y < 0f;
        switch (Range)
        {
            case LevelBoundRange.Below:
                top = flip ? -boxSpan : 0f;
                height = boxSpan;
                break;
            case LevelBoundRange.Above:
                top = flip ? 0f : -boxSpan;
                height = boxSpan;
                break;
            default:
                top = -boxSpan;
                height = boxSpan * 2f;
                break;
        }

        DrawRect(new Rect2(-halfWidth, top, halfWidth * 2f, height), new Color(1f, 1f, 1f, 0.5f));
    }
}
