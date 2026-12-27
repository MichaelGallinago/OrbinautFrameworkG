using Framework.Animations;
using Framework.Player.Enums;
using Godot;

namespace Framework.Player.Animation;

/// <summary>
///     Base resource holding character animation frames and update logic.
/// </summary>
public abstract partial class PlayerAnimationData : Resource
{
    private const int TwirlFrameDuration = 4;
    private const int FlipStartFrame = 61;
    private const int MaxExtendedFlipLoops = 2;
    private const float DashSpeedThreshold = 10f;

    protected const int MoveTimingBase = 9;
    protected const int PushTimingMultiplier = 4;
    protected const float RunSpeedThreshold = 6f;

    protected virtual (int StartFrame, int Timing) SkidParameters => (3, 6);
    protected virtual (int StartFrame, int Timing) TransformParameters => (12, 3);
    protected virtual (int StartFrame, int Timing) BreatheParameters => (0, 24);
    protected virtual (int StartFrame, int Timing) BounceParameters => (0, 48);
    protected virtual (int StartFrame, int Timing) ActClearParameters => (0, 12);

    [Export] public SpriteFrames IdleFrames { get; set; } = null!;
    [Export] public SpriteFrames WaitFrames { get; set; } = null!;
    [Export] public SpriteFrames WalkFrames { get; set; } = null!;
    [Export] public SpriteFrames RunFrames { get; set; } = null!;
    [Export] public SpriteFrames? DashFrames { get; set; }
    [Export] public SpriteFrames SpinFrames { get; set; } = null!;
    [Export] public SpriteFrames SpinDashFrames { get; set; } = null!;
    [Export] public SpriteFrames PushFrames { get; set; } = null!;
    [Export] public SpriteFrames DuckFrames { get; set; } = null!;
    [Export] public SpriteFrames LookUpFrames { get; set; } = null!;
    [Export] public SpriteFrames GrabFrames { get; set; } = null!;
    [Export] public SpriteFrames HurtFrames { get; set; } = null!;
    [Export] public SpriteFrames DeathFrames { get; set; } = null!;
    [Export] public SpriteFrames? DrownFrames { get; set; }
    [Export] public SpriteFrames SkidFrames { get; set; } = null!;
    [Export] public SpriteFrames TransformFrames { get; set; } = null!;
    [Export] public SpriteFrames BreatheFrames { get; set; } = null!;
    [Export] public SpriteFrames BounceFrames { get; set; } = null!;
    [Export] public SpriteFrames TwirlFrames { get; set; } = null!;
    [Export] public SpriteFrames BalanceFrames { get; set; } = null!;
    [Export] public SpriteFrames FlipFrames { get; set; } = null!;
    [Export] public SpriteFrames FlipFlippedFrames { get; set; } = null!;
    [Export] public SpriteFrames ActClearFrames { get; set; } = null!;

    /// <summary>
    ///     Updates the animation state and sprite of <paramref name="player" />.
    /// </summary>
    public abstract void Update(PlayerNode player);

    /// <summary>
    ///     Checks if the animator has the requested frames; starts them if not, or returns <see langword="true" /> when
    ///     the animation timer elapses.
    /// </summary>
    protected static bool StartOrFinish(Animator animator, SpriteFrames frames, int startFrame, int timing)
    {
        if (animator.Frames == frames) return animator.Timer < 0;
        animator.Start(frames, 0, startFrame, timing);
        return false;
    }

    /// <summary>
    ///     Computes speed-scaled frame timing in steps with a minimum duration of 1 step.
    /// </summary>
    protected static int ComputeSpeedTiming(float speed, float timingBase, float multiplier = 1f) =>
        (int)MathF.Floor(Math.Max(1f, timingBase - Math.Abs(speed)) * multiplier);

    /// <summary>
    ///     Starts <paramref name="frames" /> on <paramref name="animator" /> when changed, or updates its frame duration
    ///     in steps when already playing.
    /// </summary>
    protected static void StartOrUpdateDuration(Animator animator, SpriteFrames frames, int duration)
    {
        if (animator.Frames != frames)
            animator.Start(frames, 0, 0, duration);
        else
            animator.Duration = duration;
    }

    /// <summary>
    ///     Starts <paramref name="frames" /> on <paramref name="animator" /> only if they are not already active.
    /// </summary>
    protected static void StartIfChanged(
        Animator animator, SpriteFrames frames, int startFrame, int timing, int initialFrame = 0)
    {
        if (animator.Frames != frames)
            animator.Start(frames, initialFrame, startFrame, timing);
    }

    /// <summary>
    ///     Selects walk, run, or dash frames based on speed and whether dash frames are enabled.
    /// </summary>
    protected SpriteFrames SelectStandardMoveFrames(float absoluteSpeed, bool allowDash = true)
    {
        if (absoluteSpeed < RunSpeedThreshold) return WalkFrames;
        if (absoluteSpeed < DashSpeedThreshold || !allowDash) return RunFrames;
        return DashFrames ?? RunFrames;
    }

    /// <summary>
    ///     Handles common animations shared across all characters. Returns <see langword="true" /> if handled.
    /// </summary>
    protected bool UpdateCommonAnimation(PlayerNode player, Animator animator)
    {
        switch (player.Animation)
        {
            case PlayerAnimation.Skid:
                UpdateOneShot(player, animator, SkidFrames, SkidParameters);
                return true;

            case PlayerAnimation.Transform:
                UpdateOneShot(player, animator, TransformFrames, TransformParameters);
                return true;

            case PlayerAnimation.Breathe:
                UpdateOneShot(player, animator, BreatheFrames, BreatheParameters);
                return true;

            case PlayerAnimation.Bounce:
                UpdateOneShot(player, animator, BounceFrames, BounceParameters);
                return true;

            case PlayerAnimation.Twirl:
                if (animator.Frames != TwirlFrames)
                    animator.Start(TwirlFrames, 0, 0, TwirlFrameDuration);
                else if (player.VelocityY >= 0)
                    player.Animation = PlayerAnimation.Move;
                return true;

            case PlayerAnimation.Hurt:
                animator.SetFrames(HurtFrames);
                return true;
            case PlayerAnimation.Death:
                animator.SetFrames(DeathFrames);
                return true;
            case PlayerAnimation.Drown:
                animator.SetFrames(DrownFrames ?? DeathFrames);
                return true;

            case PlayerAnimation.SpinDash:
                if (animator.Frames != SpinDashFrames)
                    animator.Start(SpinDashFrames, 0, 0, 1);
                return true;

            case PlayerAnimation.Flip:
            case PlayerAnimation.FlipExtended:
                UpdateFlip(player, animator);
                return true;

            case PlayerAnimation.ActClear:
            {
                (int startFrame, int timing) = ActClearParameters;
                if (animator.Frames != ActClearFrames)
                    animator.Start(ActClearFrames, 0, startFrame, timing);
                return true;
            }

            default:
                return false;
        }
    }

    private static void UpdateOneShot(
        PlayerNode player, Animator animator, SpriteFrames frames, (int StartFrame, int Timing) parameters)
    {
        if (StartOrFinish(animator, frames, parameters.StartFrame, parameters.Timing))
            player.Animation = PlayerAnimation.Move;
    }

    private void UpdateFlip(PlayerNode player, Animator animator)
    {
        SpriteFrames targetFrames = player.Facing >= 0 ? FlipFrames : FlipFlippedFrames;
        if (animator.Frames != FlipFrames && animator.Frames != FlipFlippedFrames)
        {
            animator.Start(targetFrames, 0, FlipStartFrame, 1);
        }
        else if (animator.Timer < 0)
        {
            if (player.Animation == PlayerAnimation.FlipExtended && animator.PlayCount < MaxExtendedFlipLoops)
                animator.Restart(false);
            else
                player.Animation = PlayerAnimation.Move;
        }

        animator.SetFrames(targetFrames);
    }
}
