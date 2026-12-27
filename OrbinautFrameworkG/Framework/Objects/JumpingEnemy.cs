using Framework.Animations;
using Framework.Utilities;
using Godot;

namespace Framework.Objects;

[AutoAnimate(8)]
public abstract partial class JumpingEnemy : Enemy
{
    private const float Gravity = 0.09375f;
    private const float FastThresholdY = 192f;
    private const int AscendFrameDuration = 8;
    private const int FastFrameDuration = 4;

    public float VelocityY { get; private set; }

    [Export] public float JumpVelocityY { get; set; } = -7f;

    public override void _Ready()
    {
        VelocityY = JumpVelocityY;
    }

    public override void ReCreate()
    {
        Position = SpawnPosition;
        VelocityY = JumpVelocityY;
        Animator.Clear(0);
    }

    public override void EarlyUpdatePost()
    {
        base.EarlyUpdatePost();
        if (!IsAlive) return;

        float stepScale = Game.Current.StepScale;
        float nextVelocityY = VelocityY + Gravity * stepScale;

        float positionY = Position.Y + MathG.StepDeltaLagging(VelocityY, nextVelocityY, stepScale);
        Position = new Vector2(Position.X, positionY);
        VelocityY = nextVelocityY;

        if (Position.Y >= SpawnPosition.Y - FastThresholdY)
        {
            if (Position.Y >= SpawnPosition.Y)
            {
                Position = new Vector2(Position.X, SpawnPosition.Y);
                VelocityY = JumpVelocityY;
            }

            if (VelocityY >= 0f)
            {
                if (Animator.Timer > 0)
                    Animator.Clear(0);
            }
            else if (Animator.Timer == 0 && SpriteFrames is not null)
            {
                Animator.Start(SpriteFrames, 0, 0, AscendFrameDuration);
            }
        }
        else
        {
            Animator.Duration = FastFrameDuration;
        }
    }
}
