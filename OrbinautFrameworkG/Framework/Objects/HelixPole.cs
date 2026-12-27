using Framework.Animations;
using Framework.Culling;
using Framework.GameObjects;
using Framework.Player;
using Framework.Player.Collision;
using Framework.Rooms;
using Godot;

namespace Framework.Objects;

[GameObject]
[Culler(CullAction.Pause)]
[AutoAnimate]
public sealed partial class HelixPole : AnimatedSprite2D
{
    public const int FrameDuration = 12;
    public const int TotalFrames = 8;
    public const float StepWidth = 16f;
    public const float HalfWidth = 64f;
    public const float HalfHeight = 16f;
    public const float HitboxWidth = 16f;
    public const float HitboxHeight = 32f;

    private float _offsetX;

    public void ReCreate()
    {
        ReCreateCore();
        _offsetX = 0f;
    }

    public void EarlyUpdatePost()
    {
        Game game = Game.Current;

        int frameIndex = (int)MathF.Floor(game.FrameCounter / (float)FrameDuration) % TotalFrames;
        if (Animator.Frame != frameIndex)
            Animator.RestoreFrame(frameIndex);

        _offsetX = StepWidth * frameIndex;
        GetHitboxBounds(out float boundsLeft, out float boundsTop, out float boundsRight, out float boundsBottom);

        foreach (PlayerNode player in Room.Current.Players)
            CheckPlayerHit(player, boundsLeft, boundsTop, boundsRight, boundsBottom);
    }

    public void GetHitboxBounds(out float left, out float top, out float right, out float bottom)
    {
        left = Position.X - HalfWidth + _offsetX;
        right = left + HitboxWidth;
        top = Position.Y - HalfHeight;
        bottom = top + HitboxHeight;
    }

    private void CheckPlayerHit(
        PlayerNode player, float boundsLeft, float boundsTop, float boundsRight, float boundsBottom)
    {
        if (PlayerCollision.CollisionPlayer(player, false, boundsLeft, boundsTop, boundsRight, boundsBottom))
            player.Hurt(this);
    }
}
