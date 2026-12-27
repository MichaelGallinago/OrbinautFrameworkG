using System.Runtime.CompilerServices;
using Framework.Player.Enums;
using Framework.Utilities;
using Godot;

namespace Framework.Player.Collision;

/// <summary>
///     Manages character hitboxes, radius extents, and collision masks.
/// </summary>
public sealed class PlayerHitbox
{
    private const float NormalRadiusX = 10f;
    private const float NormalRadiusXSpin = 8f;
    private const float TailsRadiusYNormal = 16f;
    private const float TailsRadiusYSpin = 15f;
    private const float KnucklesRadiusYNormal = 20f;
    private const float KnucklesRadiusYSpin = 15f;
    private const float AmyRadiusYNormal = 17f;
    private const float AmyRadiusYSpin = 13f;
    private const float SonicRadiusYNormal = 20f;
    private const float SonicRadiusYSpin = 15f;
    private const int HammerDashMaskCount = 4;
    private int _bottom;
    private int _bottomExtra;
    private int _lastCollisionFacing;
    private int _lastCollisionMaskVersion = -1;
    private Vector2 _lastCollisionPosition = new(float.NaN, float.NaN);
    private int _left;
    private int _leftExtra;

    private int _maskVersion;
    private int _right;
    private int _rightExtra;
    private int _top;
    private int _topExtra;

    public float RadiusXNormal { get; private set; }
    public float RadiusYNormal { get; private set; }
    public float RadiusXSpin { get; private set; }
    public float RadiusYSpin { get; private set; }
    public float RadiusX { get; set; }
    public float RadiusY { get; set; }
    public float RadiusWall { get; private set; }
    public PlayerMask Mask { get; private set; }
    public PlayerMask ExtraMask { get; private set; }

    public void Initialize(PlayerCharacter character)
    {
        RadiusXNormal = NormalRadiusX;
        RadiusXSpin = NormalRadiusXSpin;
        (RadiusYNormal, RadiusYSpin) = character switch
        {
            PlayerCharacter.Tails => (TailsRadiusYNormal, TailsRadiusYSpin),
            PlayerCharacter.Knuckles => (KnucklesRadiusYNormal, KnucklesRadiusYSpin),
            PlayerCharacter.Amy => (AmyRadiusYNormal, AmyRadiusYSpin),
            _ => (SonicRadiusYNormal, SonicRadiusYSpin)
        };

        RadiusX = RadiusXNormal;
        RadiusY = RadiusYNormal;
        RadiusWall = RadiusXNormal + 1f;
        Mask = default;
        ExtraMask = default;
        _lastCollisionMaskVersion = -1;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void GetCollisionBounds(
        Vector2 position,
        int facing,
        bool useExtraMask,
        out int left,
        out int top,
        out int right,
        out int bottom)
    {
        if (position != _lastCollisionPosition ||
            facing != _lastCollisionFacing ||
            _maskVersion != _lastCollisionMaskVersion)
        {
            _lastCollisionPosition = position;
            _lastCollisionFacing = facing;
            _lastCollisionMaskVersion = _maskVersion;

            ComputeBounds(position, facing, Mask, out _left, out _top, out _right, out _bottom);
            ComputeBounds(
                position,
                facing,
                ExtraMask,
                out _leftExtra,
                out _topExtra,
                out _rightExtra,
                out _bottomExtra);
        }

        if (useExtraMask)
        {
            left = _leftExtra;
            top = _topExtra;
            right = _rightExtra;
            bottom = _bottomExtra;
        }
        else
        {
            left = _left;
            top = _top;
            right = _right;
            bottom = _bottom;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void UpdateHitbox(PlayerNode player, Game? game = null)
    {
        game ??= Game.Current;

        PlayerMask mask = ResolveBaseMask(player, game);
        PlayerMask extraMask = ResolveExtraMask(player, mask);

        if (mask.Equals(Mask) && extraMask.Equals(ExtraMask)) return;

        Mask = mask;
        ExtraMask = extraMask;
        _maskVersion++;
    }

    public bool IsExtraHitboxActive() => Mask != ExtraMask;

    private static void ComputeBounds(
        Vector2 position,
        int facing,
        PlayerMask mask,
        out int left,
        out int top,
        out int right,
        out int bottom)
    {
        int maskLeft = mask.Left;
        int maskRight = mask.Right + 1;

        if (facing < 0)
        {
            maskLeft = -(mask.Right + 1);
            maskRight = -mask.Left;
        }

        left = (int)MathF.Floor(position.X + maskLeft);
        top = (int)MathF.Floor(position.Y + mask.Top);
        right = (int)MathF.Floor(position.X + maskRight) - 1;
        bottom = (int)MathF.Floor(position.Y + mask.Bottom + 1) - 1;
    }

    private PlayerMask ResolveBaseMask(PlayerNode player, Game game)
    {
        switch (player.PlayerType)
        {
            case PlayerCharacter.Tails:
                return RadiusY.IsExactlyEqual(RadiusYNormal) ? PlayerMasks.TailsNormal : PlayerMasks.TailsSpin;

            case PlayerCharacter.Knuckles:
                if (player.Animation is PlayerAnimation.Duck or PlayerAnimation.GlideLand &&
                    player.IsDuckHitboxActive && game.Rules.PlayerPhysics < PhysicsSet.S3)
                    return PlayerMasks.KnucklesDuck;

                if (RadiusY.IsExactlyEqual(RadiusYNormal)) return PlayerMasks.KnucklesNormal;
                return RadiusY.IsExactlyEqual(RadiusYSpin) ? PlayerMasks.KnucklesSpin : PlayerMasks.KnucklesGlide;

            case PlayerCharacter.Amy:
                return RadiusY.IsExactlyEqual(RadiusYNormal) ? PlayerMasks.AmyNormal : PlayerMasks.AmySpin;

            default:
                if (player is { Animation: PlayerAnimation.Duck, IsDuckHitboxActive: true } &&
                    game.Rules.PlayerPhysics < PhysicsSet.S3) return PlayerMasks.SonicDuck;

                return RadiusY.IsExactlyEqual(RadiusYNormal) ? PlayerMasks.SonicNormal : PlayerMasks.SonicSpin;
        }
    }

    private static PlayerMask ResolveExtraMask(PlayerNode player, PlayerMask baseMask)
    {
        if (player.Action == PlayerAction.HammerSpin) return PlayerMasks.AmySpinHammer;

        if (player.Animation == PlayerAnimation.HammerDash)
            return (player.ImageIndex % HammerDashMaskCount) switch
            {
                0 => PlayerMasks.AmyAttack1,
                1 => PlayerMasks.AmyAttack2,
                2 => PlayerMasks.AmyAttack3,
                _ => PlayerMasks.AmyAttack4
            };

        return player.ShieldState == ShieldState.DoubleSpin ? PlayerMasks.SonicAttack : baseMask;
    }
}
