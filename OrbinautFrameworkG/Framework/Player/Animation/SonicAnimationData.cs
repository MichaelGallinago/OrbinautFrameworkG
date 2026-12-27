using Framework.Animations;
using Framework.Player.Enums;
using Godot;

namespace Framework.Player.Animation;

public sealed partial class SonicAnimationData : PlayerAnimationData
{
    private const float SuperDashSpeedThreshold = 8f;
    private const int IdleTimeout = 180;
    private const int IdleSuperDuration = 8;
    private const int WaitStartFrame = 6;
    private const int WaitTiming = 6;
    private const int SpinTimingBase = 5;
    private const int SuperWalkFlickerPeriod = 4;
    private const int CrouchLookDuration = 4;
    private const int GrabDuration = 20;
    private const int BalanceDuration = 10;
    private const int BalanceFlipDuration = 20;
    private const int BalancePanicDuration = 4;

    [Export] public SpriteFrames IdleSuperFrames { get; set; } = null!;
    [Export] public SpriteFrames WalkSuperFrames { get; set; } = null!;
    [Export] public SpriteFrames WalkSuperAlternateFrames { get; set; } = null!;
    [Export] public SpriteFrames DashSuperFrames { get; set; } = null!;
    [Export] public SpriteFrames DropDashFrames { get; set; } = null!;
    [Export] public SpriteFrames PushSuperFrames { get; set; } = null!;
    [Export] public SpriteFrames DuckSuperFrames { get; set; } = null!;
    [Export] public SpriteFrames BalanceSuperFrames { get; set; } = null!;
    [Export] public SpriteFrames? BalanceFlipFrames { get; set; }
    [Export] public SpriteFrames BalancePanicFrames { get; set; } = null!;
    [Export] public SpriteFrames BalanceTurnFrames { get; set; } = null!;

    public override void Update(PlayerNode player)
    {
        Animator? animator = player.Animator;
        if (animator is null) return;

        Game game = Game.Current;

        if (UpdateCommonAnimation(player, animator)) return;

        switch (player.Animation)
        {
            case PlayerAnimation.Idle: UpdateIdle(player, animator); break;
            case PlayerAnimation.Move: UpdateMove(player, animator, game); break;
            case PlayerAnimation.Spin: UpdateSpin(player, animator); break;

            case PlayerAnimation.Push:
            {
                SpriteFrames pushSprite = player.SuperTimer > 0 ? PushSuperFrames : PushFrames;
                StartOrUpdateDuration(
                    animator,
                    pushSprite,
                    ComputeSpeedTiming(player.Speed, MoveTimingBase, PushTimingMultiplier));

                break;
            }

            case PlayerAnimation.Duck: UpdateDuck(player, animator); break;

            case PlayerAnimation.LookUp:
                StartIfChanged(animator, LookUpFrames, 1, CrouchLookDuration);
                break;

            case PlayerAnimation.Grab:
                StartIfChanged(animator, GrabFrames, 0, GrabDuration);
                break;

            case PlayerAnimation.Balance:
            case PlayerAnimation.BalanceFlip:
            case PlayerAnimation.BalancePanic:
            case PlayerAnimation.BalanceTurn: UpdateBalance(player, animator); break;
        }
    }

    private void UpdateIdle(PlayerNode player, Animator animator)
    {
        if (player.SuperTimer > 0)
        {
            StartIfChanged(animator, IdleSuperFrames, 0, IdleSuperDuration);
        }
        else if (StartOrFinish(animator, IdleFrames, 0, IdleTimeout))
        {
            player.Animation = PlayerAnimation.Wait;
            animator.Start(WaitFrames, 0, WaitStartFrame, WaitTiming);
        }
    }

    private void UpdateSpin(PlayerNode player, Animator animator)
    {
        if (player is { Action: PlayerAction.DropDash, DropDashCharge: >= PlayerNode.ParameterDropDashCharge })
            StartIfChanged(animator, DropDashFrames, 0, 1);
        else
            StartOrUpdateDuration(animator, SpinFrames, ComputeSpeedTiming(player.Speed, SpinTimingBase));
    }

    private void UpdateDuck(PlayerNode player, Animator animator)
    {
        if (player.SuperTimer > 0)
            animator.SetFrames(DuckSuperFrames);
        else
            StartIfChanged(animator, DuckFrames, 1, CrouchLookDuration);
    }

    private void UpdateBalance(PlayerNode player, Animator animator)
    {
        switch (player.Animation)
        {
            case PlayerAnimation.Balance:
                StartIfChanged(
                    animator,
                    player.SuperTimer > 0 ? BalanceSuperFrames : BalanceFrames,
                    0,
                    BalanceDuration);
                break;

            case PlayerAnimation.BalanceFlip:
                if (BalanceFlipFrames is not null)
                    StartIfChanged(animator, BalanceFlipFrames, 0, BalanceFlipDuration);
                break;

            case PlayerAnimation.BalancePanic:
                StartIfChanged(animator, BalancePanicFrames, 0, BalancePanicDuration);
                break;

            case PlayerAnimation.BalanceTurn:
                animator.SetFrames(BalanceTurnFrames);
                break;
        }
    }

    private void UpdateMove(PlayerNode player, Animator animator, Game game)
    {
        float absoluteSpeed = Math.Abs(player.Speed);
        int moveTiming = ComputeSpeedTiming(absoluteSpeed, MoveTimingBase);

        SpriteFrames moveSprite = player.SuperTimer > 0
            ? absoluteSpeed < SuperDashSpeedThreshold ? WalkSuperFrames : DashSuperFrames
            : SelectStandardMoveFrames(absoluteSpeed, game.Rules.Dash);

        if (animator.Frames != moveSprite && animator.Frames != WalkSuperAlternateFrames)
            animator.Start(moveSprite, 0, 0, moveTiming);
        else
            animator.Duration = moveTiming;

        if (game.FrameCounter % SuperWalkFlickerPeriod <= 1)
        {
            if (animator.Frames == WalkSuperFrames)
                animator.SetFrames(WalkSuperAlternateFrames);
        }
        else if (animator.Frames == WalkSuperAlternateFrames)
        {
            animator.SetFrames(WalkSuperFrames);
        }
    }
}
