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
[Culler(CullAction.Destroy)]
public partial class Projectile : AnimatedSprite2D
{
    private const float ReflectSpeed = 8f;

    public bool IsReflected { get; private set; }
    public float VelocityX { get; set; }
    public float VelocityY { get; set; }
    public float Gravity { get; set; }

    protected virtual float FacingVelocityX => 0f;

    public virtual void EarlyUpdatePost()
    {
        Game game = Game.Current;

        float stepScale = game.StepScale;

        if (!IsReflected)
            CheckPlayerCollisions(game);

        float nextVelocityY = VelocityY + Gravity * stepScale;
        Position = new Vector2(
            Position.X + VelocityX * stepScale,
            Position.Y + MathG.StepDeltaLagging(VelocityY, nextVelocityY, stepScale));
        VelocityY = nextVelocityY;
    }

    public override void _EnterTree()
    {
        EnterTreeCore();

        ZIndex++;
    }

    public void SetFacing(float direction)
    {
        Scale = new Vector2(direction, 1f);
        VelocityX = FacingVelocityX * (direction < 0f ? -1f : 1f);
    }

    protected void ApplyFacingVelocity() => VelocityX = FacingVelocityX * (Scale.X < 0f ? -1f : 1f);

    private void CheckPlayerCollisions(Game game)
    {
        Rect2 bounds = GetBoundingBox();
        ReadOnlySpan<PlayerNode> players = Room.Current.Players;

        for (var i = 0; i < players.Length; i++)
            if (TryCollideWithPlayer(game, players[i], i, bounds))
                return;
    }

    private bool TryCollideWithPlayer(Game game, PlayerNode player, int playerIndex, Rect2 bounds)
    {
        if (!PlayerCollision.CollisionPlayer(
                player, false,
                bounds.Position.X, bounds.Position.Y,
                bounds.End.X, bounds.End.Y)) return false;

        bool canReflect = game.Session.GetPlayerShield(playerIndex) > ShieldType.Normal ||
                          player.ShieldState == ShieldState.DoubleSpin;

        if (canReflect)
        {
            ReflectFrom(player);
            return true;
        }

        player.Hurt(this);
        return false;
    }

    private void ReflectFrom(PlayerNode player)
    {
        float arctan = MathG.Atan2(player.Position.Y - Position.Y, player.Position.X - Position.X);
        float angle = MathG.GetAngleRounded(arctan);

        IsReflected = true;
        VelocityX = -ReflectSpeed * MathG.Cos(angle);
        VelocityY = -ReflectSpeed * MathG.Sin(angle);
        Gravity = 0f;
    }
}
