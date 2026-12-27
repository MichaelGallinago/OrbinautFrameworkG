using Framework.Animations;
using Framework.GameObjects;
using Framework.Input;
using Framework.Player.Animation;
using Godot;

namespace Framework.Objects.Continue;

[GameObject]
public abstract partial class ParentContinue : AnimatedSprite2D
{
    private const int DashStep = 16;
    private const int PressAnimationDuration = 5;
    private const float MaxAnimationDuration = 9f;
    private const float DashVelocityThreshold = 7f;
    private const float RunVelocityThreshold = 6f;

    private SpriteFrames? _dashFrames;
    private SpriteFrames? _idleFrames;
    private SpriteFrames? _runFrames;
    private bool _startPressed;
    private SpriteFrames? _walkFrames;

    [Export] private PlayerAnimationData _animations = null!;
    [Export] private AudioStream _spinChargeSound = null!;

    public float VelocityCharge { get; private set; }

    private float VelocityChargeTarget { get; set; }
    private float VelocityChargeAcceleration { get; set; }

    public virtual void EarlyUpdatePost()
    {
        Game game = Game.Current;

        if (!TryHandleStartPress(game, Animator)) return;

        AdvanceCharge(game.StepScale);
        UpdateChargeAnimation(Animator);
    }

    protected void InitializeContinue(
        float chargeTarget,
        float chargeAcceleration,
        int initialDuration,
        float positionOffsetY = 0f,
        bool useDashFrames = false)
    {
        if (positionOffsetY != 0f)
            Position = new Vector2(Position.X, Position.Y + positionOffsetY);

        VelocityChargeTarget = chargeTarget;
        VelocityChargeAcceleration = chargeAcceleration;

        _idleFrames = _animations?.IdleFrames;
        _walkFrames = _animations?.WalkFrames;
        _runFrames = _animations?.RunFrames;
        _dashFrames = useDashFrames ? _animations?.DashFrames : null;

        SpriteFrames? frames = SpriteFrames;
        if (frames is not null)
            Animator.Start(frames, 0, 0, initialDuration);
    }

    private bool TryHandleStartPress(Game game, Animator animator)
    {
        if (_startPressed) return true;
        if (!game.Input.CheckPressed(0).IsPressed(InputAction.Start)) return false;

        _startPressed = true;

        SpriteFrames? pressFrames = _idleFrames;
        if (pressFrames is not null)
            animator.Start(pressFrames, 0, 0, PressAnimationDuration);

        game.Audio?.PlaySfx(_spinChargeSound);
        return true;
    }

    private void AdvanceCharge(float stepScale)
    {
        if (VelocityCharge >= VelocityChargeTarget)
            Position = new Vector2(Position.X + DashStep * stepScale, Position.Y);

        VelocityCharge += VelocityChargeAcceleration * stepScale;
    }

    private void UpdateChargeAnimation(Animator animator)
    {
        SpriteFrames? idleFrames = _idleFrames;
        if (animator.Frames == idleFrames && !(animator.Timer < 0 || animator.Frame > 0)) return;

        SpriteFrames? targetFrames = _walkFrames;
        var duration = (int)MathF.Max(1, MaxAnimationDuration - MathF.Abs(VelocityCharge));

        targetFrames = VelocityCharge switch
        {
            >= DashVelocityThreshold when _dashFrames is not null => _dashFrames,
            >= RunVelocityThreshold when _runFrames is not null => _runFrames,
            _ => targetFrames
        };

        if (targetFrames is null) return;

        if (animator.Frames != targetFrames)
            animator.Start(targetFrames, 0, 0, duration);
        else
            animator.Duration = duration;
    }
}
