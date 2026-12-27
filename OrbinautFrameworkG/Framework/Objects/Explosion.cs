using Framework.Animations;
using Framework.Culling;
using Framework.GameObjects;
using Godot;

namespace Framework.Objects;

[GameObject]
[Culler(CullAction.Destroy)]
[AutoAnimate(2, 26)]
public sealed partial class Explosion : AnimatedSprite2D
{
    public void EarlyUpdatePre()
    {
        if (Animator.Timer < 0)
            Destroy();
    }
}
