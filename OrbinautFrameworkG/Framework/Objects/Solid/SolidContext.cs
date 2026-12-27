using System.Runtime.CompilerServices;
using Framework.GameObjects;
using Framework.Player;
using Framework.Player.Enums;
using Godot;

namespace Framework.Objects.Solid;

public readonly struct SolidContext
{
    private const float DefaultGripY = 4f;
    private const float ItemBoxClipRangeY = 16f;
    private const float ItemBoxMarginX = 4f;
    private const float TopOnlyMinClipY = -16f;
    private const float MaxFloorClipY = 16f;
    private const float CrushThresholdX = 16f;

    private readonly SolidBody _solid;
    private readonly IGameObject _owner;
    private readonly PlayerNode _player;
    private readonly SolidType _type;
    private readonly SolidBounds _solidBounds;
    private readonly PlayerBounds _playerBounds;
    private readonly bool _vanillaCollision;
    private readonly bool _useS3Method;
    private readonly int _playerIndex;

    private SolidContext(
        SolidBody solid,
        IGameObject owner,
        PlayerNode player,
        SolidType type,
        SolidBounds solidBounds,
        PlayerBounds playerBounds,
        bool vanillaCollision,
        bool useS3Method,
        int playerIndex)
    {
        _solid = solid;
        _owner = owner;
        _player = player;
        _type = type;
        _solidBounds = solidBounds;
        _playerBounds = playerBounds;
        _vanillaCollision = vanillaCollision;
        _useS3Method = useS3Method;
        _playerIndex = playerIndex;
    }

    public static SolidContext Create(SolidBody solid, PlayerNode player, SolidType type, Game game) =>
        Create(solid, player, type, game, solid.Owner.GetBoundingBox());

    public static SolidContext Create(
        SolidBody solid, PlayerNode player, SolidType type, Game game, Rect2 bounds)
    {
        IGameObject owner = solid.Owner;
        Vector2 ownerPosition = owner.Position;
        var solidBounds = new SolidBounds(
            MathF.Floor(ownerPosition.X),
            MathF.Floor(ownerPosition.Y),
            MathF.Floor(bounds.Position.X),
            MathF.Floor(bounds.Position.Y),
            MathF.Floor(bounds.End.X) - 1f,
            MathF.Floor(bounds.End.Y) - 1f);

        float playerX = MathF.Floor(player.Position.X);
        float playerY = MathF.Floor(player.Position.Y);
        float playerRadiusX = player.RadiusWall;
        float playerRadiusY = player.RadiusY;
        var playerBounds = new PlayerBounds(
            playerX,
            playerY,
            playerRadiusX,
            playerRadiusY,
            playerX - playerRadiusX,
            playerY - playerRadiusY,
            playerX + playerRadiusX - 1f,
            playerY + playerRadiusY - 1f);

        return new SolidContext(
            solid,
            owner,
            player,
            type,
            solidBounds,
            playerBounds,
            !game.Rules.BetterSolidCollision,
            game.Rules.PlayerPhysics >= PhysicsSet.S3,
            player.PlayerIndex);
    }

    public void MovePlayerAlongSolid()
    {
        float slopeOffset = GetSlopeOffset();
        float landingSlopeOffset = GetLandingSlopeOffset(slopeOffset);
        float newX = _player.Position.X + (_solidBounds.OriginX - MathF.Floor(_solid.PreviousX));
        float newY = _solidBounds.Top - _playerBounds.RadiusY + landingSlopeOffset;
        _player.Position = new Vector2(newX, newY);

        float newPlayerX = MathF.Floor(_player.Position.X);
        float newPlayerLeft = newPlayerX - _playerBounds.RadiusX;
        float newPlayerRight = newPlayerX + _playerBounds.RadiusX - 1f;
        bool pointOnly = _vanillaCollision && _type >= SolidType.Top;
        bool onTop = _player.IsGrounded &&
                     IsWithinHorizontalBounds(newPlayerX, newPlayerLeft, newPlayerRight, pointOnly);

        if (!onTop)
            _player.OnObject = null;
        else
            _solid.Touch[_playerIndex] = SolidTouch.Top;
    }

    public void HandleSolidCollision()
    {
        if (!TryComputeClips(out SolidClips clips))
        {
            _player.ClearSolidPushBy(_owner);
            return;
        }

        if (_type == SolidType.ItemBox)
        {
            HandleItemBoxCollision(in clips);
            return;
        }

        HandleRegularSolidCollision(in clips);
    }

    public void HandleTopOnlyCollision()
    {
        if (!IsWithinHorizontalBounds(_playerBounds.X, _playerBounds.Left, _playerBounds.Right, _vanillaCollision))
            return;

        float slopeOffset = GetSlopeOffset();
        (float _, float playerBottomOffset) = CalculateVerticalOffsets(slopeOffset, DefaultGripY);
        float yClip = _solidBounds.Top - 1f - playerBottomOffset;

        if (yClip is >= TopOnlyMinClipY and <= 0f)
            AttachPlayer(_solidBounds.Top + GetLandingSlopeOffset(slopeOffset));
    }

    private bool TryComputeClips(out SolidClips clips)
    {
        if (_playerBounds.Right < _solidBounds.Left - 1f || _playerBounds.Left > _solidBounds.Right + 1f)
        {
            clips = default;
            return false;
        }

        float gripY = _type == SolidType.ItemBox ? 0f : DefaultGripY;
        float slopeOffset = GetSlopeOffset();
        (float playerTopOffset, float playerBottomOffset) = CalculateVerticalOffsets(slopeOffset, gripY);

        float secondLeft = _solidBounds.Left - 1f;
        float secondRight = _solidBounds.Right + 1f;
        if (!RectanglesIntersect(
                _playerBounds.Left, playerTopOffset, _playerBounds.Right, playerBottomOffset,
                secondLeft, _solidBounds.Top, secondRight, _solidBounds.Bottom))
        {
            clips = default;
            return false;
        }

        float xClip = _playerBounds.X < _solidBounds.OriginX
            ? _playerBounds.Right - _solidBounds.Left + 1f
            : _playerBounds.Left - _solidBounds.Right - 1f;
        float yClip = _playerBounds.Y < _solidBounds.OriginY
            ? playerBottomOffset - _solidBounds.Top + 1f
            : playerTopOffset - _solidBounds.Bottom - 1f - (_vanillaCollision ? gripY : 0f);

        clips = new SolidClips(xClip, yClip, gripY, GetLandingSlopeOffset(slopeOffset));
        return true;
    }

    private void HandleItemBoxCollision(in SolidClips clips)
    {
        if (clips.Y < ItemBoxClipRangeY &&
            _playerBounds.X >= _solidBounds.Left - ItemBoxMarginX &&
            _playerBounds.X <= _solidBounds.Right + ItemBoxMarginX)
        {
            AttachPlayer(_solidBounds.Top + clips.LandingSlopeOffset);
            return;
        }

        HandleHorizontalCollision(clips.X);
    }

    private void HandleRegularSolidCollision(in SolidClips clips)
    {
        bool canCollideVertical = MathF.Abs(clips.X) >= MathF.Abs(clips.Y);
        bool canCollideHorizontal = MathF.Abs(clips.Y) > clips.GripY;

        if (_useS3Method)
        {
            canCollideVertical |= !canCollideHorizontal;
            canCollideHorizontal = true;
        }

        if (canCollideVertical)
        {
            if (clips.Y < 0f)
            {
                if (TryHandleBottomCollision(clips.X, clips.Y)) return;
            }
            else
            {
                HandleTopCollision(clips.Y, clips.LandingSlopeOffset);
                return;
            }
        }

        if (!canCollideHorizontal)
        {
            _player.ClearSolidPushBy(_owner);
            return;
        }

        HandleHorizontalCollision(clips.X);
    }

    private bool TryHandleBottomCollision(float xClip, float yClip)
    {
        if (_type == SolidType.Sides) return false;

        if (_player is { VelocityY: 0f, IsGrounded: true })
        {
            if (MathF.Abs(xClip) < CrushThresholdX) return false;
            _player.Kill();
            return true;
        }

        if (_player.VelocityY < 0f)
        {
            if (_useS3Method && !_player.IsGrounded)
                _player.Speed = 0f;

            _player.Position += new Vector2(0f, -yClip);
            _player.VelocityY = 0f;
        }

        _solid.Touch[_playerIndex] = SolidTouch.Bottom;
        return true;
    }

    private void HandleTopCollision(float yClip, float landingSlopeOffset)
    {
        if (yClip < MaxFloorClipY && _type != SolidType.Sides)
        {
            if (_player.VelocityY < 0f) return;

            if (IsWithinHorizontalBounds(_playerBounds.X, _playerBounds.Left, _playerBounds.Right, _vanillaCollision))
                AttachPlayer(_solidBounds.Top + landingSlopeOffset);
        }
        else
        {
            _player.ClearSolidPushBy(_owner);
        }
    }

    private void HandleHorizontalCollision(float xClip)
    {
        _solid.Touch[_playerIndex] = _playerBounds.X < _solidBounds.OriginX ? SolidTouch.Left : SolidTouch.Right;

        _player.SetPushAnimationBy = _player.IsGrounded ? _owner : null;

        if (xClip != 0f && MathF.Sign(xClip) == MathF.Sign(_player.VelocityX))
        {
            _player.Speed = 0f;
            _player.VelocityX = 0f;

            _solid.Push[_playerIndex] = _player.IsGrounded;
        }

        _player.Position += new Vector2(-xClip, 0f);
    }

    private void AttachPlayer(float boundsTop)
    {
        _solid.Touch[_playerIndex] = SolidTouch.Top;

        switch (_type)
        {
            case SolidType.FullNoLand or SolidType.TopNoLand: return;
            case SolidType.FullClearPlayer or SolidType.TopClearPlayer:
                _player.ResetSubstate();
                break;
        }

        _player.Position = new Vector2(_player.Position.X, boundsTop - _player.RadiusY);
        _player.Speed = _player.VelocityX;
        _player.VelocityY = 0f;
        _player.Angle = 0f;
        _player.OnObject = _owner;

        if (!_player.IsGrounded)
            _player.Land();
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private float GetSlopeOffset()
    {
        float[] offsets = _solid.Offsets;
        if (offsets.Length == 0) return 0f;

        float relativeX = _playerBounds.X - _solidBounds.Left;
        int index = _owner.Scale.X >= 0f
            ? (int)relativeX
            : (int)(_solidBounds.Right - _solidBounds.Left - relativeX);
        return offsets[Math.Clamp(index, 0, offsets.Length - 1)] * MathF.Sign(_owner.Scale.Y);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private float GetLandingSlopeOffset(float slopeOffset) =>
        _vanillaCollision || _owner.Scale.Y >= 0f ? slopeOffset : 0f;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private (float TopOffset, float BottomOffset) CalculateVerticalOffsets(float slopeOffset, float gripY) =>
        _vanillaCollision
            ? (_playerBounds.Top - slopeOffset + gripY, _playerBounds.Bottom - slopeOffset + gripY)
            : _owner.Scale.Y >= 0f
                ? (_playerBounds.Top, _playerBounds.Bottom - slopeOffset + gripY)
                : (_playerBounds.Top - slopeOffset, _playerBounds.Bottom + gripY);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool IsWithinHorizontalBounds(float x, float left, float right, bool pointOnly) => pointOnly
        ? x >= _solidBounds.Left && x <= _solidBounds.Right
        : right >= _solidBounds.Left && left <= _solidBounds.Right;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool RectanglesIntersect(
        float firstLeft, float firstTop, float firstRight, float firstBottom,
        float secondLeft, float secondTop, float secondRight, float secondBottom) =>
        firstLeft <= secondRight && firstRight >= secondLeft &&
        firstTop <= secondBottom && firstBottom >= secondTop;

    private readonly record struct SolidBounds(
        float OriginX,
        float OriginY,
        float Left,
        float Top,
        float Right,
        float Bottom);

    private readonly record struct PlayerBounds(
        float X,
        float Y,
        float RadiusX,
        float RadiusY,
        float Left,
        float Top,
        float Right,
        float Bottom);

    private readonly record struct SolidClips(
        float X,
        float Y,
        float GripY,
        float LandingSlopeOffset);
}
