using Framework.Animations;
using Framework.Culling;
using Framework.GameObjects;
using Godot;

namespace Framework.Player.Effects;

[GameObject]
[Culler(CullAction.Destroy)]
[AutoAnimate]
public partial class ShieldSparkle : AnimatedSprite2D
{
    private const int Lifetime = 24;
    private const int FrameStep = 2;
    private const int FrameCount = 2;
    private const float StepOffset = 2f;
    private const int HorizontalSplitIndex = 2;

    private int _displayTimer;

    public int SparkleIndex { get; set; }

    public virtual void EarlyUpdatePre()
    {
        if (!Game.Current.AdvanceBaseStep) return;

        Visible = !Visible;

        if (_displayTimer < Lifetime)
        {
            int frame = _displayTimer / FrameStep % FrameCount;
            Animator.RestoreFrame(frame);

            _displayTimer++;

            float x = Position.X + (SparkleIndex < HorizontalSplitIndex ? -StepOffset : StepOffset);
            float y = Position.Y + (SparkleIndex % 2 == 0 ? -StepOffset : StepOffset);
            Position = new Vector2(x, y);
        }
        else
        {
            Destroy();
        }
    }
}
