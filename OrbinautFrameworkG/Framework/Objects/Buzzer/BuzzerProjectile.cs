using Framework.Animations;

namespace Framework.Objects.Buzzer;

[AutoAnimate(4)]
public sealed partial class BuzzerProjectile : Projectile
{
    private const float InitialSpeed = 1.5f;

    protected override float FacingVelocityX => -InitialSpeed;

    public override void _Ready()
    {
        ApplyFacingVelocity();
        VelocityY = InitialSpeed;
    }
}
