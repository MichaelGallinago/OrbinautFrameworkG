using Framework.Animations;
using Framework.Culling;
using Framework.GameObjects;
using Framework.Player;
using Framework.Player.Collision;
using Framework.Player.Enums;
using Framework.Rooms;
using Framework.Utilities;
using Godot;

namespace Framework.Objects;

[GameObject]
[Culler(CullAction.Pause)]
[AutoAnimate]
public sealed partial class Bumper : AnimatedSprite2D
{
    private const float BumperForce = 7f;
    private const int BounceStartFrame = 1;
    private const int BounceLoopbackFrame = 3;
    private const int BounceFrameDuration = 4;

    [Export] private AudioStream _sound = null!;

    public void ReCreate() => Animator.Clear(0);

    public void EarlyUpdatePost()
    {
        Game game = Game.Current;

        if (Animator.Timer < 0)
            Animator.Clear(0);

        Rect2 bounds = GetBoundingBox();
        foreach (PlayerNode player in Room.Current.Players)
            UpdatePlayerCollision(game, player, bounds);
    }

    private void UpdatePlayerCollision(Game game, PlayerNode player, Rect2 bounds)
    {
        if (!PlayerCollision.CollisionPlayer(
                player,
                false,
                bounds.Position.X,
                bounds.Position.Y,
                bounds.End.X,
                bounds.End.Y))
            return;

        LaunchPlayer(game, player);
    }

    private void LaunchPlayer(Game game, PlayerNode player)
    {
        game.Audio?.PlaySfx(_sound);

        float angle = MathG.GetVectorRounded(player.Position.X - Position.X, player.Position.Y - Position.Y);

        player.IsJumping = false;
        player.IsGrounded = false;
        player.AirLockFlag = false;
        player.SetPushAnimationBy = null;
        player.VelocityX = BumperForce * MathG.Sin(angle);
        player.VelocityY = BumperForce * MathG.Cos(angle);
        player.State = PlayerState.Default;

        if (Animator.Timer != 0) return;

        if (SpriteFrames is not null)
            Animator.Start(SpriteFrames, BounceStartFrame, BounceLoopbackFrame, BounceFrameDuration);
    }
}
