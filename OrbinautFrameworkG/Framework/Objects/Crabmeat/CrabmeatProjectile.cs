using Framework.Animations;

namespace Framework.Objects.Crabmeat;

[AutoAnimate(2)]
public sealed partial class CrabmeatProjectile : Projectile
{
    private const int InitialZOffset = 2;
    private const float InitialVelocityY = -4f;
    private const float ProjectileGravity = 0.21815f;

    protected override float FacingVelocityX => 1f;

    public override void _Ready()
    {
        ZIndex -= InitialZOffset;
        ApplyFacingVelocity();
        VelocityY = InitialVelocityY;
        Gravity = ProjectileGravity;
    }
}
