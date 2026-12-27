using System.Runtime.CompilerServices;
using Framework.Animations;
using Framework.Player.Enums;
using Framework.Utilities;
using Godot;

namespace Framework.Player.Animation;

/// <summary>
///     Updates player visual rotation and delegates sprite frame selection to character animation data.
/// </summary>
public static class PlayerAnimator
{
    private const float ManiaDeadZone = 4f * MathG.AngleIncrement;
    private const float ManiaFastSpeedThreshold = 6f;
    private const float ManiaFastDivisor = 2f;
    private const float ManiaSlowDivisor = 4f;
    private const float MinGroundRotationAngle = MathG.SixteenthCircle;
    private const float MaxGroundRotationAngle = MathG.FifteenSixteenthCircle;
    private const float AngleSnapStep = MathG.EighthCircle;
    private const float AngleSnapInverseStep = 1f / AngleSnapStep;
    private const float AngleSnapOffset = MathG.SixteenthCircle;

    public static void Update(PlayerNode player)
    {
        Game game = Game.Current;
        bool useMania = game.Rules.RotationMode == RotationMode.Mania;
        (float low, float high) rotationBounds = GetRotationBounds();
        float targetGroundAngle = player.Angle > rotationBounds.low && player.Angle < rotationBounds.high
            ? player.Angle
            : 0f;

        if (player.IsGrounded)
            player.VisualAngle = useMania
                ? UpdateManiaGroundAngle(player, targetGroundAngle)
                : CeilAngle(targetGroundAngle);
        else if (useMania)
            player.VisualAngle =
                player.VisualAngle != 0f || targetGroundAngle != 0f ? player.Angle : player.VisualAngle;
        else
            player.VisualAngle = CeilAngle(player.Angle);

        EnsureAnimationData(player);
        player.AnimationData?.Update(player);

        Animator? animator = player.Animator;
        if (player.Animation != PlayerAnimation.Spin || animator is null || animator.Timer == animator.Duration)
            player.Scale = new Vector2(player.Facing, 1f);

        float visualAngle = player.Animation is PlayerAnimation.Move or PlayerAnimation.HammerDash
            ? player.VisualAngle
            : 0f;
        float rotation = -player.Facing * visualAngle;
        if (animator is null || rotation.IsExactlyEqual(player.AppliedSpriteRotation)) return;

        player.AppliedSpriteRotation = rotation;
        animator.Sprite.Rotation = rotation;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static (float Low, float High) GetRotationBounds()
    {
        Game game = Game.Current;
        bool isSonic1 = game.Rules.PlayerPhysics == PhysicsSet.S1;
        float sonic1Offset = isSonic1 ? 1f * MathG.DegreesToRadians : 0f;
        return (MinGroundRotationAngle, MaxGroundRotationAngle + sonic1Offset);
    }

    public static bool MatchesCharacter(PlayerAnimationData data, PlayerCharacter character) => character switch
    {
        PlayerCharacter.Tails => data is TailsAnimationData,
        PlayerCharacter.Knuckles => data is KnucklesAnimationData,
        PlayerCharacter.Amy => data is AmyAnimationData,
        _ => data is SonicAnimationData
    };

    private static float UpdateManiaGroundAngle(PlayerNode player, float targetGroundAngle)
    {
        if (player.Angle is <= ManiaDeadZone or >= MathF.Tau - ManiaDeadZone) return 0f;

        float difference = targetGroundAngle - player.VisualAngle;
        float delta = Math.Abs(difference);
        float clockwiseDelta = Math.Abs(difference + MathF.Tau);
        float counterClockwiseDelta = Math.Abs(difference - MathF.Tau);

        if (delta > counterClockwiseDelta)
            difference -= MathF.Tau;
        else if (delta > clockwiseDelta)
            difference += MathF.Tau;

        float divisor = Math.Abs(player.Speed) >= ManiaFastSpeedThreshold ? ManiaFastDivisor : ManiaSlowDivisor;
        float smoothing = player.StepScale.IsExactlyEqual(1f)
            ? 1f / divisor
            : 1f - MathG.Pow(1f - 1f / divisor, player.StepScale);
        float visualAngle = (player.VisualAngle + difference * smoothing) % MathF.Tau;
        return visualAngle < 0f ? visualAngle + MathF.Tau : visualAngle;
    }

    private static void EnsureAnimationData(PlayerNode player) =>
        player.AnimationData ??= Game.Current.Catalog.GetAnimationData(player.PlayerType);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static float CeilAngle(float angle) =>
        MathF.Ceiling((angle - AngleSnapOffset) * AngleSnapInverseStep) * AngleSnapStep;
}
