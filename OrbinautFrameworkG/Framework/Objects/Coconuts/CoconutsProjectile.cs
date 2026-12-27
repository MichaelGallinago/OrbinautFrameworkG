using Framework.Animations;

namespace Framework.Objects.Coconuts;

[AutoAnimate(1)]
public sealed partial class CoconutsProjectile : Projectile
{
    private const float InitialGravity = 0.125f;

    protected override float FacingVelocityX => -1f;

    public override void _Ready()
    {
        ApplyFacingVelocity();
        VelocityY = -1f;
        Gravity = InitialGravity;
    }
}
