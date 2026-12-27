using System.Runtime.CompilerServices;
using Framework.Animations;
using Framework.Culling;
using Framework.GameObjects;
using Framework.Objects.Solid;
using Framework.Player;
using Framework.Rooms;
using Godot;

namespace Framework.Objects.Spikes;

[GameObject]
[Solid]
[Culler(CullAction.Reset)]
public sealed partial class SpikesNode : Sprite2D
{
    private const int RetractDistance = 32;
    private const int RetractDelay = 60;
    private const int RetractStep = 8;

    private bool _boundsCacheValid;
    private Vector2 _cachedScale = Vector2.One;
    private Rect2 _cachedSpikesLocalRect;
    private bool _hasCachedTexture;
    private int _retractDirection;
    private float _retractOffset;
    private int _retractTimer;

    [Export] private AudioStream _spikesSound = null!;
    [Export] private AudioStream _hurtSound = null!;

    public new Texture2D? Texture
    {
        get => base.Texture;
        set
        {
            base.Texture = value;
            _boundsCacheValid = false;
        }
    }

    public new bool RegionEnabled
    {
        get => base.RegionEnabled;
        set
        {
            base.RegionEnabled = value;
            _boundsCacheValid = false;
        }
    }

    public new Rect2 RegionRect
    {
        get => base.RegionRect;
        set
        {
            base.RegionRect = value;
            _boundsCacheValid = false;
        }
    }

    public new Vector2 Offset
    {
        get => base.Offset;
        set
        {
            base.Offset = value;
            _boundsCacheValid = false;
        }
    }

    public new bool Centered
    {
        get => base.Centered;
        set
        {
            base.Centered = value;
            _boundsCacheValid = false;
        }
    }

    [Export] public SpikesOrientation Orientation { get; set; } = SpikesOrientation.Horizontal;
    [Export] public bool Retract { get; set; }

    public new Vector2 Scale
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _boundsCacheValid ? _cachedScale : base.Scale;
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        set
        {
            base.Scale = value;
            _cachedScale = value;
        }
    }

    public Rect2 GetSpriteRect()
    {
        EnsureBoundsCache();
        Vector2 position = Position;
        return _hasCachedTexture
            ? SpriteBounds.ToWorldRect(position, _cachedSpikesLocalRect, _cachedScale)
            : SpriteBounds.Empty(position);
    }

    public void ReCreate()
    {
        _boundsCacheValid = false;
        ReCreateCore();
        InitializeRetract();
    }

    public void EarlyUpdatePost()
    {
        Game game = Game.Current;

        if (Retract && game.AdvanceBaseStep)
            UpdateRetract(game);

        foreach (PlayerNode player in Room.Current.Players)
            UpdatePlayer(player);
    }

    public override void _Ready()
    {
        EnsureBoundsCache();
        InitializeRetract();
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void EnsureBoundsCache()
    {
        if (_boundsCacheValid) return;

        Texture2D? texture = base.Texture;
        _cachedScale = base.Scale;
        if (texture is null)
        {
            _hasCachedTexture = false;
            _cachedSpikesLocalRect = default;
        }
        else
        {
            _hasCachedTexture = true;
            Vector2 size = base.RegionEnabled ? base.RegionRect.Size : texture.GetSize();
            _cachedSpikesLocalRect = SpriteBounds.LocalRect(base.Centered, base.Offset, size);
        }

        _boundsCacheValid = true;
    }

    private void UpdatePlayer(PlayerNode player)
    {
        if (Orientation == SpikesOrientation.Horizontal)
            UpdateHorizontal(player);
        else
            UpdateVertical(player);
    }

    private void InitializeRetract()
    {
        EnsureBoundsCache();
        _retractDirection = MathF.Sign(Orientation == SpikesOrientation.Horizontal ? _cachedScale.X : _cachedScale.Y);
        _retractTimer = 0;
        _retractOffset = 0f;
    }

    private void UpdateRetract(Game game)
    {
        EnsureBoundsCache();
        float axis = Orientation == SpikesOrientation.Horizontal ? _cachedScale.X : _cachedScale.Y;
        float start = Orientation == SpikesOrientation.Horizontal ? SpawnPosition.X : SpawnPosition.Y;

        if (_retractTimer == 0)
        {
            _retractOffset += RetractStep * _retractDirection;

            if (MathF.Abs(_retractOffset) >= RetractDistance || MathF.Sign(axis) != MathF.Sign(_retractOffset))
            {
                _retractOffset = MathF.Sign(axis) >= 0f
                    ? Math.Clamp(_retractOffset, 0f, RetractDistance)
                    : Math.Clamp(_retractOffset, -(float)RetractDistance, 0f);

                _retractTimer = RetractDelay;
                _retractDirection *= -1;
            }
        }
        else if (--_retractTimer == 0)
        {
            var visible = false;

            SetAxisValue(start);
            visible |= IsDrawn();

            SetAxisValue(start + RetractDistance * MathF.Sign(axis));
            visible |= IsDrawn();

            if (visible)
                game.Audio?.PlaySfx(_spikesSound);
        }

        SetAxisValue(start + _retractOffset);
    }

    private void SetAxisValue(float value) => Position = Orientation == SpikesOrientation.Horizontal
        ? new Vector2(value, Position.Y)
        : new Vector2(Position.X, value);

    private void UpdateHorizontal(PlayerNode player)
    {
        EnsureBoundsCache();
        SolidTouch hurtSide = _cachedScale.X >= 0f ? SolidTouch.Left : SolidTouch.Right;

        Solid.Resolve(player, SolidType.Full);

        if (Solid.Touch[player.PlayerIndex] == hurtSide)
            player.Hurt(this, _hurtSound);
    }

    private void UpdateVertical(PlayerNode player)
    {
        EnsureBoundsCache();
        SolidTouch hurtSide = _cachedScale.Y >= 0f ? SolidTouch.Top : SolidTouch.Bottom;
        SolidType type = player.IsInvincible() ? SolidType.Full : SolidType.FullClearPlayer;

        Solid.Resolve(player, type);

        if (Solid.Touch[player.PlayerIndex] == hurtSide)
            player.Hurt(this, _hurtSound);
    }
}
