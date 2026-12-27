using Framework.Animations;

namespace Framework.Objects.Newtron;

[AutoAnimate(2)]
public sealed partial class NewtronProjectile : Projectile
{
    private const float MoveSpeed = 2f;

    protected override float FacingVelocityX => -MoveSpeed;

    public override void _Ready()
    {
        ApplyFacingVelocity();
    }

    public override void EarlyUpdatePost()
    {
        if (!IsDrawn())
        {
            Destroy();
            return;
        }

        base.EarlyUpdatePost();
    }
}
