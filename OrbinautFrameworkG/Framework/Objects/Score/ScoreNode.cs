using Framework.Culling;
using Framework.GameObjects;
using Framework.Utilities;
using Godot;

namespace Framework.Objects.Score;

[GameObject]
[Culler(CullAction.Destroy)]
public sealed partial class ScoreNode : AnimatedSprite2D, IPoolable
{
    private const int DefaultZIndex = -10;
    private const int ComboLowThreshold = 4;
    private const int ComboHighThreshold = 16;
    private const int ComboMidFrame = 4;
    private const int ComboMaxFrame = 5;
    private const float StartVelocityY = -3f;
    private const float Gravity = 0.09375f;

    private float _velocityY;

    public int Combo
    {
        get;
        set
        {
            field = value;
            Animator.RestoreFrame(GetComboFrame(value));
        }
    }

    public void EarlyUpdatePost()
    {
        if (_velocityY < 0f)
        {
            float stepScale = Game.Current.StepScale;
            float nextVelocityY = _velocityY + Gravity * stepScale;
            Position = new Vector2(
                Position.X,
                Position.Y + MathG.StepDeltaLagging(_velocityY, nextVelocityY, stepScale));
            _velocityY = nextVelocityY;
        }
        else
        {
            Destroy();
        }
    }

    public void ResetForPool(int? zIndex = null)
    {
        Combo = 0;
        ZAsRelative = true;
        ZIndex = zIndex ?? DefaultZIndex;
        InitializeEffect();
    }

    public override void _EnterTree()
    {
        EnterTreeCore();
        if (ReturnToPool is not null) return;

        InitializeEffect();
    }

    private void InitializeEffect()
    {
        _velocityY = StartVelocityY;
        Animator.SetFrames(SpriteFrames);
        Animator.RestoreFrame(GetComboFrame(Combo));
    }

    private static int GetComboFrame(int combo) => combo switch
    {
        < ComboLowThreshold => combo,
        < ComboHighThreshold => ComboMidFrame,
        _ => ComboMaxFrame
    };
}
