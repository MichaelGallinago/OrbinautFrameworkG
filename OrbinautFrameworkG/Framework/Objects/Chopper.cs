namespace Framework.Objects;

public sealed partial class Chopper : JumpingEnemy
{
    private const float DefaultJumpVelocityY = -7f;

    public Chopper()
    {
        JumpVelocityY = DefaultJumpVelocityY;
    }
}
