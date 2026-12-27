using Framework.Animations;
using Framework.Player.Enums;
using Godot;

namespace Framework.Player.Animation;

public sealed partial class AmyAnimationData : PlayerAnimationData
{
    private const int IdleTimeout = 240;
    private const int WaitTiming = 2;
    private const int Wait2TriggerPlayCount = 16;
    private const int Wait2StartFrame = 18;
    private const int SpinTimingBase = 5;
    private const int CrouchLookDuration = 4;
    private const int GrabDuration = 20;
    private const int BalanceDuration = 8;
    private const int HammerDashDuration = 3;

    protected override (int StartFrame, int Timing) TransformParameters => (11, 3);
    protected override (int StartFrame, int Timing) BounceParameters => (11, 4);
    protected override (int StartFrame, int Timing) ActClearParameters => (43, 1);

    [Export] public SpriteFrames Wait2Frames { get; set; } = null!;
    [Export] public SpriteFrames SpinHammerFrames { get; set; } = null!;
    [Export] public SpriteFrames HammerDashFrames { get; set; } = null!;

    public override void Update(PlayerNode player)
    {
        Animator? animator = player.Animator;
        if (animator is null) return;
        if (UpdateCommonAnimation(player, animator)) return;

        switch (player.Animation)
        {
            case PlayerAnimation.Idle:
                if (StartOrFinish(animator, IdleFrames, 0, IdleTimeout))
                {
                    player.Animation = PlayerAnimation.Wait;
                    animator.Start(WaitFrames, 0, 0, WaitTiming);
                }

                break;

            case PlayerAnimation.Wait:
                if (animator.Frames != Wait2Frames && animator.PlayCount == Wait2TriggerPlayCount)
                    animator.Start(Wait2Frames, 0, Wait2StartFrame, WaitTiming);
                break;

            case PlayerAnimation.Move:
            {
                float absoluteSpeed = Math.Abs(player.Speed);
                int moveDuration = ComputeSpeedTiming(absoluteSpeed, MoveTimingBase);
                StartOrUpdateDuration(animator, SelectStandardMoveFrames(absoluteSpeed), moveDuration);
                break;
            }

            case PlayerAnimation.Spin: UpdateSpin(player, animator); break;

            case PlayerAnimation.Push:
                int pushDuration = ComputeSpeedTiming(player.Speed, MoveTimingBase, PushTimingMultiplier);
                StartOrUpdateDuration(animator, PushFrames, pushDuration);
                break;

            case PlayerAnimation.Duck:
                StartIfChanged(animator, DuckFrames, 1, CrouchLookDuration);
                break;

            case PlayerAnimation.LookUp:
                StartIfChanged(animator, LookUpFrames, 1, CrouchLookDuration);
                break;

            case PlayerAnimation.Grab:
                StartIfChanged(animator, GrabFrames, 0, GrabDuration);
                break;

            case PlayerAnimation.Balance:
                StartIfChanged(animator, BalanceFrames, 0, BalanceDuration);
                break;

            case PlayerAnimation.HammerDash:
                StartIfChanged(animator, HammerDashFrames, 0, HammerDashDuration);
                break;
        }
    }

    private void UpdateSpin(PlayerNode player, Animator animator)
    {
        int spinTiming = ComputeSpeedTiming(player.Speed, SpinTimingBase);
        SpriteFrames targetFrames = player.Action == PlayerAction.HammerSpin ? SpinHammerFrames : SpinFrames;

        if (animator.Frames != SpinFrames && animator.Frames != SpinHammerFrames)
            animator.Start(targetFrames, 0, 0, spinTiming);
        else
            animator.Duration = spinTiming;

        animator.SetFrames(targetFrames);
    }
}
