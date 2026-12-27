namespace Framework.Objects;

public sealed partial class Masher : JumpingEnemy
{
    private const float DefaultJumpVelocityY = -5f;

    public Masher()
    {
        JumpVelocityY = DefaultJumpVelocityY;
    }
}
