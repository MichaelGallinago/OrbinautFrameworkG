using Framework.Culling;
using Framework.GameObjects;
using Godot;

namespace Framework.Objects.MotoBug;

[GameObject]
[Culler(CullAction.Destroy)]
public sealed partial class MotoBugSmoke : AnimatedSprite2D, IPoolable
{
    private const int LoopbackFrame = 11;
    private const int FrameDuration = 2;

    public void EarlyUpdatePost()
    {
        if (Animator.Timer < 0)
            Destroy();
    }

    public void ResetForPool(int? zIndex = null)
    {
        ZAsRelative = true;
        ZIndex = (zIndex ?? 0) - 1;
        Animator.Start(SpriteFrames, 0, LoopbackFrame, FrameDuration);
    }

    public override void _Ready()
    {
        ZIndex -= 1;

        Animator.Start(SpriteFrames, 0, LoopbackFrame, FrameDuration);
    }
}
