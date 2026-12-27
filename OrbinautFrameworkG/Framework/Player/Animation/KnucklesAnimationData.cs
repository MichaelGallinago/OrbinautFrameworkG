using Framework.Animations;
using Framework.Player.Enums;
using Godot;

namespace Framework.Player.Animation;

public sealed partial class KnucklesAnimationData : PlayerAnimationData
{
    private const int IdleTimeout = 300;
    private const int WaitStartFrame = 99;
    private const int StandardTiming = 6;
    private const int SpinTimingBase = 5;
    private const int BalanceFlipStartOffset = 4;
    private const int BalanceStartFrame = 33;
    private const int BalanceTiming = 4;
    private const int GlideStraightFrame = 0;
    private const int GlideDiagonalFrame = 1;
    private const int GlideTurnFrame = 2;
    private const int ClimbLedgeStartFrame = 2;
    private const float GlideLowAngleLimit = MathF.PI / 6f;
    private const float GlideMidAngleLimit = MathF.PI / 3f;
    private const float GlideHighMidAngleLimit = 2f * MathF.PI / 3f;
    private const float GlideHighAngleLimit = 5f * MathF.PI / 6f;

    protected override (int StartFrame, int Timing) SkidParameters => (3, 4);
    protected override (int StartFrame, int Timing) TransformParameters => (11, 3);
    protected override (int StartFrame, int Timing) ActClearParameters => (5, 6);

    [Export] public SpriteFrames GlideFrames { get; set; } = null!;
    [Export] public SpriteFrames GlideFallFrames { get; set; } = null!;
    [Export] public SpriteFrames SlideFrames { get; set; } = null!;
    [Export] public SpriteFrames ClimbFrames { get; set; } = null!;
    [Export] public SpriteFrames ClimbLedgeFrames { get; set; } = null!;

    public override void Update(PlayerNode player)
    {
        Animator? animator = player.Animator;
        if (animator is null) return;

        if (UpdateCommonAnimation(player, animator)) return;

        switch (player.Animation)
        {
            case PlayerAnimation.Idle:
            case PlayerAnimation.Wait:
                UpdateIdleOrWait(player, animator);
                break;

            case PlayerAnimation.Move:
            {
                float absoluteSpeed = Math.Abs(player.Speed);
                SpriteFrames moveSprite = absoluteSpeed < RunSpeedThreshold ? WalkFrames : RunFrames;

                StartOrUpdateDuration(animator, moveSprite, ComputeSpeedTiming(absoluteSpeed, MoveTimingBase));
                break;
            }

            case PlayerAnimation.Spin:
                StartOrUpdateDuration(animator, SpinFrames, ComputeSpeedTiming(player.Speed, SpinTimingBase));
                break;

            case PlayerAnimation.Push:
                StartOrUpdateDuration(animator, PushFrames, ComputeSpeedTiming(player.Speed, MoveTimingBase));
                break;

            case PlayerAnimation.Duck: StartIfChanged(animator, DuckFrames, 1, StandardTiming); break;
            case PlayerAnimation.LookUp: StartIfChanged(animator, LookUpFrames, 1, StandardTiming); break;
            case PlayerAnimation.Grab: animator.SetFrames(GrabFrames); break;
            case PlayerAnimation.Balance:
            case PlayerAnimation.BalanceFlip: UpdateBalance(player, animator); break;
            default: UpdateGlideOrClimb(player, animator); break;
        }
    }

    private void UpdateIdleOrWait(PlayerNode player, Animator animator)
    {
        if ((animator.Frames != IdleFrames && animator.Frames != WaitFrames)
            || (animator.Frames == WaitFrames && animator.Timer < 0))
        {
            player.Animation = PlayerAnimation.Idle;
            animator.Start(IdleFrames, 0, 0, IdleTimeout);
        }
        else if (animator.Frames == IdleFrames && animator.Timer < 0)
        {
            player.Animation = PlayerAnimation.Wait;
            animator.Start(WaitFrames, 0, WaitStartFrame, StandardTiming);
        }
    }

    private void UpdateBalance(PlayerNode player, Animator animator)
    {
        int startSequence = player.Animation == PlayerAnimation.BalanceFlip ? BalanceFlipStartOffset : 0;
        StartIfChanged(animator, BalanceFrames, BalanceStartFrame, BalanceTiming, startSequence);
    }

    private void UpdateGlideOrClimb(PlayerNode player, Animator animator)
    {
        switch (player.Animation)
        {
            case PlayerAnimation.GlideAir: UpdateGlideAir(player, animator); break;

            case PlayerAnimation.GlideFall:
                StartIfChanged(animator, GlideFallFrames, 1, StandardTiming, player.GlideValue);
                break;

            case PlayerAnimation.GlideGround: SetFrameResetLoop(animator, SlideFrames); break;

            case PlayerAnimation.GlideLand:
                animator.SetFrames(DuckFrames);
                animator.RestoreFrame(1);
                animator.Timer = 0;
                break;

            case PlayerAnimation.ClimbWall: SetFrameResetLoop(animator, ClimbFrames); break;

            case PlayerAnimation.ClimbLedge:
                StartIfChanged(animator, ClimbLedgeFrames, ClimbLedgeStartFrame, StandardTiming);
                break;
        }
    }

    private void UpdateGlideAir(PlayerNode player, Animator animator)
    {
        float angle = Math.Abs(player.GlideAngle) % MathF.PI;
        int frame = angle switch
        {
            < GlideLowAngleLimit or > GlideHighAngleLimit => GlideStraightFrame,
            < GlideMidAngleLimit or > GlideHighMidAngleLimit => GlideDiagonalFrame,
            _ => GlideTurnFrame
        };

        animator.SetFrames(GlideFrames);
        animator.RestoreFrame(frame);
        animator.Timer = 0;
    }

    private static void SetFrameResetLoop(Animator animator, SpriteFrames frames)
    {
        if (animator.Frames != frames) animator.RestoreFrame(0);

        animator.SetFrames(frames);
        animator.Timer = 0;
    }
}
