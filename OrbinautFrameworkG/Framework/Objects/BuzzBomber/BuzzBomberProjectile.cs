using Godot;

namespace Framework.Objects.BuzzBomber;

public sealed partial class BuzzBomberProjectile : Projectile
{
    private const int DefaultWaitTimer = 13;
    private const float SpeedX = 2f;
    private const float InitialVelocityY = 2f;
    private const int FlareLoopbackFrame = 1;
    private const int FlareFrameDuration = 8;
    private const int ProjectileFrameDuration = 2;

    [Export] private SpriteFrames _flareFrames = null!;
    [Export] private SpriteFrames _projectileFrames = null!;

    public int WaitTimer { get; set; } = DefaultWaitTimer;
    public bool HasFired { get; set; }
    protected override float FacingVelocityX => -SpeedX;

    public override void _Ready()
    {
        ApplyFacingVelocity();
        VelocityY = InitialVelocityY;
        Visible = false;
    }

    public override void EarlyUpdatePost()
    {
        if (!Visible)
        {
            if (!Game.Current.AdvanceBaseStep || --WaitTimer >= 0) return;
            Visible = true;
            Animator.Start(_flareFrames, 0, FlareLoopbackFrame, FlareFrameDuration);

            return;
        }

        if (!HasFired)
        {
            if (Animator.Timer >= 0) return;
            HasFired = true;
            Animator.Start(_projectileFrames, 0, 0, ProjectileFrameDuration);

            return;
        }

        base.EarlyUpdatePost();
    }
}
