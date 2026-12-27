using Framework.Camera;
using Framework.Core;
using Framework.Culling;
using Framework.GameObjects;
using Framework.Objects.Ring;
using Framework.Player.Enums;
using Framework.Rooms;
using Framework.Utilities;
using Godot;

namespace Framework.Player;

/// <summary>
///     Handles player damage, ring spilling, impulses, and death transitions.
/// </summary>
public static class PlayerDamage
{
    private const float HurtImpulseX = 2f;
    private const float HurtImpulseY = -4f;
    private const float DeathImpulseY = -7f;
    private const float HurtGravity = 0.1875f;
    private const float HurtUnderwaterSpeedFactor = 0.5f;
    private const float HurtUnderwaterGravityReduction = 0.15625f;
    private const float RingSpillInitialRawAngle = 72f;
    private const float RingSpillRawAngleStep = 16f;
    private const float RingSpillFastSpeed = 4f;
    private const float RingSpillSlowSpeed = 2f;
    private const int HurtInvincibilityFramesDefault = 120;
    private const int MaxSpilledRings = 32;
    private const int RingSpillCounterReset = 256;
    private const int FastRingSpillLastIndex = 15;

    public static void Hurt(PlayerNode player, IGameObject hazard, AudioStream? sound = null)
    {
        if (player.State == PlayerState.Hurt || player.State >= PlayerState.ManualNoInteract ||
            player.IsInvincible()) return;

        AudioStream hurtSound = sound ?? player.Sounds.Hurt;

        Game game = Game.Current;

        bool isNotShieldedPlayer1 = player.PlayerIndex == 0 && game.Session.GetPlayerShield(0) == ShieldType.None;

        if (isNotShieldedPlayer1 && game.Session.PlayerRings == 0)
        {
            Kill(player, hurtSound);
            return;
        }

        player.ResetSubstate();
        player.VelocityX = (int)MathF.Floor(player.Position.X) < (int)MathF.Floor(hazard.Position.X)
            ? -HurtImpulseX
            : HurtImpulseX;
        player.VelocityY = HurtImpulseY;
        player.Animation = PlayerAnimation.Hurt;
        player.State = PlayerState.Hurt;
        player.Speed = 0f;
        player.Gravity = HurtGravity;
        player.AirLockFlag = true;
        player.InvincibilityFrames = HurtInvincibilityFramesDefault;

        if (player.IsUnderwater)
        {
            player.VelocityX *= HurtUnderwaterSpeedFactor;
            player.VelocityY *= HurtUnderwaterSpeedFactor;
            player.Gravity -= HurtUnderwaterGravityReduction;
        }

        if (isNotShieldedPlayer1)
        {
            SpillRings(player, game);
        }
        else
        {
            game.Audio?.PlaySfx(hurtSound);
            game.Session.SetPlayerShield(player.PlayerIndex, ShieldType.None);
        }
    }

    public static void Kill(PlayerNode player, AudioStream? sound = null)
    {
        if (player.State == PlayerState.Death) return;

        Game game = Game.Current;

        if (player.PlayerIndex == 0)
        {
            game.SetState(GameState.StopObjects);
            game.AllowPause = false;
        }

        AudioStream killSound = sound ?? player.Sounds.Hurt;
        game.Audio?.PlaySfx(killSound);

        EnterDeathState(player, PlayerAnimation.Death, Game.GlobalGravity, DeathImpulseY);
    }

    public static void EnterDeathState(
        PlayerNode player, PlayerAnimation animation, float gravity, float velocityY)
    {
        player.ResetSubstate();
        player.Animation = animation;
        player.State = PlayerState.Death;
        player.Gravity = gravity;
        player.VelocityY = velocityY;
        player.VelocityX = 0f;
        player.Speed = 0f;
        player.ZAsRelative = false;
        player.ZIndex = PlayerInitializer.PriorityZIndex - player.PlayerIndex;
        player.Modulate = new Color(player.Modulate.R, player.Modulate.G, player.Modulate.B);

        ViewData? viewData = player.ViewDataReference;
        if (viewData is not null && viewData.Index == player.PlayerIndex)
            viewData.AllowUpdates = false;
    }

    private static void SpillRings(PlayerNode player, Game game)
    {
        int ringDirection = -1;
        float ringAngle = RingSpillInitialRawAngle * MathG.AngleIncrement;
        float ringSpeed = RingSpillFastSpeed;
        int count = Math.Min(game.Session.PlayerRings, MaxSpilledRings);

        for (var i = 0; i < count; i++)
        {
            RingNode ring = Room.Current.SpawnObject<RingNode>(
                player.Position.X, player.Position.Y, RingNode.DroppedZIndex);

            Culler? ringCuller = ring.Culler;
            ringCuller?.Action = CullAction.Destroy;

            ring.State = RingState.Dropped;
            ring.VelocityX = ringSpeed * MathG.Cos(ringAngle) * -ringDirection;
            ring.VelocityY = ringSpeed * -MathG.Sin(ringAngle);

            if (ringDirection == 1)
                ringAngle += RingSpillRawAngleStep * MathG.AngleIncrement;

            if (i == FastRingSpillLastIndex)
            {
                ringSpeed = RingSpillSlowSpeed;
                ringAngle = RingSpillInitialRawAngle * MathG.AngleIncrement;
            }

            ringDirection *= -1;
        }

        game.Session.PlayerRings = 0;
        game.Session.RingSpillCounter = RingSpillCounterReset;
        game.Session.LifeRewards[0] = Game.RingsThreshold;

        game.Audio?.PlaySfx(player.Sounds.RingLoss);
    }
}
