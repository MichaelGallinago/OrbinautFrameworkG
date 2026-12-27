using Framework.Culling;
using Framework.GameObjects;
using Framework.Objects.Animals;
using Framework.Objects.ExplosionDust;
using Framework.Objects.Score;
using Framework.Player;
using Framework.Player.Collision;
using Framework.Player.Enums;
using Framework.Rooms;
using Framework.Utilities;
using Godot;

namespace Framework.Objects;

[GameObject]
[Culler(CullAction.Reset)]
public abstract partial class Enemy : AnimatedSprite2D
{
    [Export] public AudioStream DestroySound { get; private set; } = null!;

    public virtual void EarlyUpdatePost()
    {
        Room room = Room.Current;
        if (room.HasWaterFlash && MathF.Floor(Position.Y) >= (room.Water?.Position.Y ?? float.MaxValue))
        {
            PlayerNode? mainPlayer = room.GetPlayer(0);
            if (mainPlayer is not null)
                ReplaceWithAnimalBy(mainPlayer);
        }
        else
        {
            PlayerNode? player = ReactToPlayers(ReactType.Badnik);
            if (player is not null)
                ReplaceWithAnimalBy(player);
        }
    }

    protected PlayerNode? ReactToPlayers(ReactType reactType)
    {
        Rect2 bounds = GetBoundingBox();
        foreach (PlayerNode player in Room.Current.Players)
            if (TryReactToPlayer(player, bounds, reactType))
                return player;

        return null;
    }

    protected PlayerNode? GetNearestPlayer()
    {
        PlayerNode? nearest = null;
        float minDistanceSquared = float.MaxValue;
        foreach (PlayerNode player in Room.Current.Players)
        {
            float deltaX = player.Position.X - Position.X;
            float deltaY = player.Position.Y - Position.Y;
            float distanceSquared = deltaX * deltaX + deltaY * deltaY;
            if (distanceSquared >= minDistanceSquared) continue;

            minDistanceSquared = distanceSquared;
            nearest = player;
        }

        return nearest;
    }

    protected static PlayerNode? GetPlayerByFrameModulo(Game game)
    {
        int playerCount = Room.Current.PlayerCount;
        int playerIndex = playerCount > 0 ? game.FrameCounter % playerCount : 0;
        return Room.Current.GetPlayer(playerIndex);
    }

    private bool TryReactToPlayer(PlayerNode player, Rect2 bounds, ReactType reactType)
    {
        if (!PlayerCollision.CollisionPlayer(player, true,
                bounds.Position.X, bounds.Position.Y,
                bounds.End.X, bounds.End.Y)) return false;

        if (!CanPlayerDamage(player))
        {
            player.Hurt(this);
            return false;
        }

        ApplyBounceVelocity(player, reactType);
        return true;
    }

    private bool CanPlayerDamage(PlayerNode player)
    {
        if (player.Animation is PlayerAnimation.HammerDash or PlayerAnimation.Spin) return true;
        if (player.IsTrueGlide() || player.Action == PlayerAction.SpinDash) return true;

        if (player.Action != PlayerAction.Flight) return player.SuperTimer > 0 || player.ItemInvincibilityTimer > 0;

        float vector = MathG.GetVectorRounded(player.Position.X - Position.X, player.Position.Y - Position.Y);
        if (Quadrant.FromAngle(vector) == Quadrant.Down) return true;

        return player.SuperTimer > 0 || player.ItemInvincibilityTimer > 0;
    }

    private void ApplyBounceVelocity(PlayerNode player, ReactType reactType)
    {
        if (player.IsGrounded) return;

        if (reactType == ReactType.Boss)
        {
            player.VelocityX *= -0.5f;
            player.VelocityY *= -0.5f;
        }
        else if (MathF.Floor(player.Position.Y) >= MathF.Floor(Position.Y) || player.VelocityY < 0f)
        {
            player.VelocityY -= player.VelocityY < 0f ? -1f : 1f;
        }
        else if (player.VelocityY > 0f)
        {
            player.VelocityY *= -1f;
        }
    }

    private void ReplaceWithAnimalBy(PlayerNode player)
    {
        player.AddScore(++player.ScoreCombo);

        ScoreNode score = Room.Current.SpawnObject<ScoreNode>(Position.X, Position.Y);
        score.Combo = player.ScoreCombo;
        Room.Current.SpawnObject<AnimalNode>(Position.X, Position.Y);
        Room.Current.SpawnObject<ExplosionDustNode>(Position.X, Position.Y);

        Game.Current.Audio?.PlaySfx(DestroySound);

        Destroy();
    }
}
