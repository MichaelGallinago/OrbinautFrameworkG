using Framework.Culling;
using Framework.GameObjects;
using Godot;

namespace Framework.Objects.ExplosionDust;

[GameObject]
[Culler(CullAction.Destroy)]
public sealed partial class ExplosionDustNode : AnimatedSprite2D, IPoolable
{
    private const int LoopbackFrame = 18;
    private const int FrameDuration = 2;

    public void EarlyUpdatePre()
    {
        if (Animator.Timer < 0)
            Destroy();
    }

    public void ResetForPool(int? zIndex = null)
    {
        ZAsRelative = true;
        ZIndex = zIndex ?? 0;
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
