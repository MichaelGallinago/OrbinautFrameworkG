using Framework.Audio;
using Framework.Input;
using Framework.Player.Effects;
using Framework.Player.Enums;
using Framework.Rooms;
using Godot;

namespace Framework.Player.Abilities;

public static class PlayerJump
{
    private const int SuperRequiredRings = 50;
    private const int SuperRequiredEmeralds = 7;
    private const int TransformDurationS3 = 26;
    private const int TransformDurationClassic = 36;
    private const int FireDashCameraDelay = 16;
    private const int LightningSparkleCount = 4;
    private const int FlightMaxTimer = 480;
    private const float BubbleDropVelocityY = 8f;
    private const float FireDashVelocityX = 8f;
    private const float LightningJumpVelocityY = -5.5f;
    private const float GlideInitialSpeed = 4f;
    private const float GlideInitialVelocityYOffset = 2f;

    private static readonly uint ActionBits = InputFrame.GetBit(InputAction.Action1) |
                                              InputFrame.GetBit(InputAction.Action2) |
                                              InputFrame.GetBit(InputAction.Action3);

    public static bool Update(PlayerNode player)
    {
        if (!player.IsJumping) return false;

        if (!player.InputDownActionAny())
            player.VelocityY = MathF.Max(player.VelocityY, player.JumpMinVelocity);

        if (player.VelocityY < player.JumpMinVelocity || player is { IsCpu: true, CpuControlTimer: 0 }) return false;

        Game game = Game.Current;

        if (TryStartSuperTransform(player, game)) return true;

        switch (player.PlayerType)
        {
            case PlayerCharacter.Sonic: UpdateSonic(player, game); break;
            case PlayerCharacter.Tails: UpdateTails(player); break;
            case PlayerCharacter.Knuckles: UpdateKnuckles(player); break;
            case PlayerCharacter.Amy: UpdateAmy(player); break;
        }

        return false;
    }

    private static bool TryStartSuperTransform(PlayerNode player, Game game)
    {
        if (!player.InputPress.IsPressed(InputAction.Action3) || player.SuperTimer != 0 ||
            game.Session is not { PlayerRings: >= SuperRequiredRings, EmeraldCount: SuperRequiredEmeralds })
            return false;

        AudioSystem? audio = game.Audio;
        audio?.PlaySfx(player.Sounds.Transform);
        audio?.PlayBgm(player.Sounds.SuperCharacterBgm);

        player.ResetSubstate();
        player.State = PlayerState.ManualNoInteract;
        player.Animation = PlayerAnimation.Transform;
        player.Action = PlayerAction.Transform;
        player.InvincibilityFrames = 0;
        player.ItemInvincibilityTimer = 0;
        player.SuperTimer = 1;
        player.TransformTimer = game.Rules.PlayerPhysics >= PhysicsSet.S3
            ? TransformDurationS3
            : TransformDurationClassic;
        player.Modulate = new Color(player.Modulate.R, player.Modulate.G, player.Modulate.B);

        return true;
    }

    private static void UpdateSonic(PlayerNode player, Game game)
    {
        ShieldType shield = game.Session.GetPlayerShield(player.PlayerIndex);

        TryStartDropDash(player, game, shield);

        if (!player.InputPressActionAny() || player.ShieldState != ShieldState.None ||
            player.SuperTimer > 0 || player.ItemInvincibilityTimer > 0) return;

        ActivateShieldAbility(player, game, shield);
    }

    private static void TryStartDropDash(PlayerNode player, Game game, ShieldType shield)
    {
        if (!game.Rules.DropDash ||
            player is not { Action: PlayerAction.None, ShieldState: ShieldState.None } ||
            player.InputDownActionAny())
            return;

        if (player is { SuperTimer: <= 0, ItemInvincibilityTimer: <= 0 } && shield > ShieldType.Normal) return;
        player.Action = PlayerAction.DropDash;
        player.DropDashCharge = 0;
    }

    private static void ActivateShieldAbility(PlayerNode player, Game game, ShieldType shield)
    {
        switch (shield)
        {
            case ShieldType.None: ActivateDoubleSpin(player, game); break;
            case ShieldType.Bubble: ActivateBubbleShield(player, game); break;
            case ShieldType.Fire: ActivateFireShield(player, game); break;
            case ShieldType.Lightning: ActivateLightningShield(player, game); break;
        }
    }

    private static void ActivateDoubleSpin(PlayerNode player, Game game)
    {
        if (!game.Rules.DoubleSpin) return;

        player.ShieldState = ShieldState.DoubleSpin;
        player.AirLockFlag = false;

        DoubleSpin spin = player.PreCreatedDoubleSpin ?? Room.Current.SpawnObject<DoubleSpin>(
            player.DoubleSpinPrefab,
            player.Position.X, player.Position.Y);
        spin.Player = player;
        spin.ResetState(player.Position.X, player.Position.Y);
        player.DoubleSpin = spin;

        game.Audio?.PlaySfx(player.Sounds.DoubleSpin);
    }

    private static void ActivateBubbleShield(PlayerNode player, Game game)
    {
        player.ShieldState = ShieldState.Active;
        player.AirLockFlag = false;
        player.VelocityX = 0f;
        player.VelocityY = BubbleDropVelocityY;

        if (player.Shield is { IsAlive: true } bubble)
            bubble.BubbleShieldDropAnimation();

        game.Audio?.PlaySfx(player.Sounds.ShieldBubble2);
    }

    private static void ActivateFireShield(PlayerNode player, Game game)
    {
        player.SetCameraDelay(FireDashCameraDelay);
        player.ShieldState = ShieldState.Active;
        player.AirLockFlag = true;
        player.VelocityX = FireDashVelocityX * player.Facing;
        player.VelocityY = 0f;

        if (player.Shield is { IsAlive: true } fire)
            fire.FireShieldDashAnimation();

        game.Audio?.PlaySfx(player.Sounds.ShieldFire2);
    }

    private static void ActivateLightningShield(PlayerNode player, Game game)
    {
        player.ShieldState = ShieldState.Disabled;
        player.AirLockFlag = false;
        player.VelocityY = LightningJumpVelocityY;

        for (var i = 0; i < LightningSparkleCount; i++)
        {
            ShieldSparkle sparkle = Room.Current.SpawnObject<ShieldSparkle>(
                player.ShieldSparklePrefab,
                player.Position.X, player.Position.Y);
            sparkle.SparkleIndex = i;
        }

        game.Audio?.PlaySfx(player.Sounds.ShieldLightning2);
    }

    private static void UpdateTails(PlayerNode player)
    {
        if (player.Action != PlayerAction.None || !player.InputPressActionAny()) return;

        player.Gravity = PlayerNode.ParameterGravityTailsDown;
        player.CarryTarget = null;
        player.AirLockFlag = false;
        player.IsJumping = false;
        player.Action = PlayerAction.Flight;
        player.FlightTimer = FlightMaxTimer;
        player.AscendTimer = 0;
        player.RadiusX = player.RadiusXNormal;
        player.RadiusY = player.RadiusYNormal;

        player.InputDown = InputFrame.WithDown(player.InputDown, player.InputDown.Down & ~ActionBits);
        player.InputPress = InputFrame.WithPress(player.InputPress, player.InputPress.Press & ~ActionBits);
    }

    private static void UpdateKnuckles(PlayerNode player)
    {
        if (player.Action != PlayerAction.None || !player.InputPressActionAny()) return;

        player.Animation = PlayerAnimation.GlideAir;
        player.Action = PlayerAction.Glide;
        player.GlideState = GlideState.Air;
        player.AirLockFlag = false;
        player.IsJumping = false;
        player.Speed = GlideInitialSpeed;
        player.GlideValue = 0;
        player.GlideAngle = player.Facing < 0 ? 0f : MathF.PI;
        player.RadiusX = player.RadiusXNormal + 1f;
        player.RadiusY = player.RadiusX;
        player.VelocityX = 0f;
        player.VelocityY = MathF.Max(0f, player.VelocityY + GlideInitialVelocityYOffset);
    }

    private static void UpdateAmy(PlayerNode player)
    {
        if (player.Action != PlayerAction.None || !player.InputPressActionAny()) return;

        Game game = Game.Current;
        if (!game.Rules.RollLock)
            player.AirLockFlag = false;

        player.Action = PlayerAction.HammerSpin;
        player.DropDashCharge = 0;

        game.Audio?.PlaySfx(player.Sounds.Hammer);
    }
}
