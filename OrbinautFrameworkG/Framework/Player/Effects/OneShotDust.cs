using Framework.Culling;
using Framework.GameObjects;
using Godot;

namespace Framework.Player.Effects;

/// <summary>
///     Base class for one-shot player dust effects that destroy themselves after their animation finishes.
/// </summary>
[GameObject]
[Culler(CullAction.Destroy)]
public abstract partial class OneShotDust : AnimatedSprite2D
{
    private const int FrameDurationDefault = 4;

    protected abstract int LoopbackFrame { get; }
    protected virtual int FrameDuration => FrameDurationDefault;

    public virtual void EarlyUpdatePre()
    {
        if (Animator.Timer < 0)
            Destroy();
    }

    public override void _EnterTree()
    {
        EnterTreeCore();
        Animator.Start(SpriteFrames, 0, LoopbackFrame, FrameDuration);
    }
}
