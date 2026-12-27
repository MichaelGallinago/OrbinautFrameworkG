using Framework.Culling;
using Framework.GameObjects;
using Godot;

namespace Framework.Objects.Sparkle;

[GameObject]
[Culler(CullAction.Destroy)]
public sealed partial class SparkleNode : AnimatedSprite2D, IPoolable
{
    private const int DefaultZIndex = -10;
    private const int LoopbackFrame = 3;
    private const int FrameDuration = 8;

    public void EarlyUpdatePre()
    {
        if (Animator.Timer < 0)
            Destroy();
    }

    public void ResetForPool(int? zIndex = null)
    {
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
        Animator.Start(SpriteFrames, 0, LoopbackFrame, FrameDuration);
    }
}
