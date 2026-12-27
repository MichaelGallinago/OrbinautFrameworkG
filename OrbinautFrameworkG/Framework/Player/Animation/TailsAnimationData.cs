using Framework.Animations;
using Framework.Player.Enums;
using Godot;

namespace Framework.Player.Animation;

public sealed partial class TailsAnimationData : PlayerAnimationData
{
    private const int IdleStartFrame = 30;
    private const int StandardTiming = 8;
    private const int SpinTiming = 2;
    private const int GrabBalanceTiming = 20;
    private const int SwimFastTiming = 4;

    protected override (int StartFrame, int Timing) SkidParameters => (2, 8);
    protected override (int StartFrame, int Timing) TransformParameters => (11, 3);
    protected override (int StartFrame, int Timing) BounceParameters => (11, 4);
    protected override (int StartFrame, int Timing) ActClearParameters => (1, 16);

    [Export] public SpriteFrames FlyFrames { get; set; } = null!;
    [Export] public SpriteFrames FlyCarryFrames { get; set; } = null!;
    [Export] public SpriteFrames FlyTiredFrames { get; set; } = null!;
    [Export] public SpriteFrames FlyCarryTiredFrames { get; set; } = null!;
    [Export] public SpriteFrames SwimFrames { get; set; } = null!;
    [Export] public SpriteFrames SwimCarryFrames { get; set; } = null!;
    [Export] public SpriteFrames SwimTiredFrames { get; set; } = null!;

    public override void Update(PlayerNode player)
    {
        Animator? animator = player.Animator;
        if (animator is null) return;

        if (UpdateCommonAnimation(player, animator)) return;

        switch (player.Animation)
        {
            case PlayerAnimation.Idle:
                if (StartOrFinish(animator, IdleFrames, IdleStartFrame, StandardTiming))
                {
                    player.Animation = PlayerAnimation.Wait;
                    animator.Start(WaitFrames, 0, 0, StandardTiming);
                }

                break;

            case PlayerAnimation.Move:
            {
                float absoluteSpeed = Math.Abs(player.Speed);
                StartOrUpdateDuration(
                    animator,
                    SelectStandardMoveFrames(absoluteSpeed),
                    ComputeSpeedTiming(absoluteSpeed, MoveTimingBase));

                break;
            }

            case PlayerAnimation.Spin: StartIfChanged(animator, SpinFrames, 0, SpinTiming); break;

            case PlayerAnimation.Push:
                StartOrUpdateDuration(
                    animator,
                    PushFrames,
                    ComputeSpeedTiming(player.Speed, MoveTimingBase, PushTimingMultiplier));

                break;

            case PlayerAnimation.Duck: animator.SetFrames(DuckFrames); break;
            case PlayerAnimation.LookUp: animator.SetFrames(LookUpFrames); break;
            case PlayerAnimation.Grab: StartIfChanged(animator, GrabFrames, 0, GrabBalanceTiming); break;

            case PlayerAnimation.Balance:
                if (StartOrFinish(animator, BalanceFrames, 0, GrabBalanceTiming))
                    player.Animation = PlayerAnimation.Move;
                break;

            case PlayerAnimation.Fly: UpdateFly(player, animator); break;
            case PlayerAnimation.FlyTired: UpdateFlyTired(player, animator); break;
            case PlayerAnimation.Swim: UpdateSwim(player, animator); break;

            case PlayerAnimation.SwimTired:
                StartIfChanged(animator, SwimTiredFrames, 0, StandardTiming);
                break;

            case PlayerAnimation.SwimCarry:
                StartIfChanged(animator, SwimCarryFrames, 0, StandardTiming);
                break;
        }
    }

    private void UpdateFly(PlayerNode player, Animator animator)
    {
        if (player.CarryTarget is null)
        {
            animator.SetFrames(FlyFrames);
            return;
        }

        animator.SetFrames(FlyCarryFrames);
        animator.RestoreFrame(player.VelocityY <= 0 ? 1 : 0);
        animator.Timer = 0;
    }

    private void UpdateFlyTired(PlayerNode player, Animator animator)
    {
        SpriteFrames targetFrames = player.CarryTarget is null ? FlyTiredFrames : FlyCarryTiredFrames;
        if (animator.Frames != FlyTiredFrames && animator.Frames != FlyCarryTiredFrames)
            animator.Start(targetFrames, 0, 0, StandardTiming);

        animator.SetFrames(targetFrames);
    }

    private void UpdateSwim(PlayerNode player, Animator animator)
    {
        if (player.CarryTarget is null)
        {
            int swimTiming = player.VelocityY <= 0 ? SwimFastTiming : StandardTiming;
            StartOrUpdateDuration(animator, SwimFrames, swimTiming);
        }
        else
        {
            StartIfChanged(animator, SwimCarryFrames, 0, StandardTiming);
        }
    }
}
