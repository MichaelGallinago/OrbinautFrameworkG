using Framework.Camera;
using Framework.GameObjects;
using Framework.Input;
using Framework.Player.Abilities;
using Framework.Player.Animation;
using Framework.Player.Enums;
using Framework.Rooms;
using Framework.Rooms.StageDirectors;
using Framework.Utilities;
using Godot;

namespace Framework.Player.Movement;

/// <summary>
///     Handles core player position integration, landing, rolling, bounds clamping, and solid attachment.
/// </summary>
public static class PlayerPhysics
{
    private const float BubbleShieldBounceUnderwater = -4f;
    private const float BubbleShieldBounceAir = -7.5f;
    private const float RollMinSpeedDefault = 0.5f;
    private const float RollMinSpeedSk = 1f;
    private const float LevelBoundBuffer = 16f;
    private const float LevelBoundRightBuffer = 24f;
    private const float LevelBoundSignPostExtra = 64f;
    private const float GlideTopBoundThreshold = 10f;
    private const float ConvexSpeedLimit = 16f;

    public static void ResetGravity(PlayerNode player) =>
        player.Gravity = player.IsUnderwater
            ? PlayerNode.ParameterGravityUnderwater
            : PlayerNode.ParameterGravityDefault;

    public static void Roll(PlayerNode player)
    {
        if (player.Animation != PlayerAnimation.Spin)
            Game.Current.Audio?.PlaySfx(player.Sounds.Roll);

        player.Position = new Vector2(player.Position.X, player.Position.Y + player.RadiusY - player.RadiusYSpin);
        player.RadiusX = player.RadiusXSpin;
        player.RadiusY = player.RadiusYSpin;
        player.Animation = PlayerAnimation.Spin;
    }

    public static void RollStart(PlayerNode player)
    {
        if (player.Animation == PlayerAnimation.Spin ||
            player.Action is PlayerAction.SpinDash or PlayerAction.HammerDash) return;

        if (player.InputDown.IsDown(InputAction.Left) ||
            player.InputDown.IsDown(InputAction.Right) ||
            !player.InputDown.IsDown(InputAction.Down)) return;

        Game game = Game.Current;
        if (game.Rules.PlayerPhysics == PhysicsSet.SK)
        {
            if (Math.Abs(player.Speed) >= RollMinSpeedSk)
                Roll(player);
            else
                player.Animation = PlayerAnimation.Duck;
        }
        else if (Math.Abs(player.Speed) >= RollMinSpeedDefault)
        {
            Roll(player);
        }
    }

    public static bool PlayerLevelBound(PlayerNode player)
    {
        ViewData? view = player.ViewDataReference;
        if (view is null) return false;

        var leftBound = (float)Math.Floor(view.LeftBound);
        var rightBound = (float)Math.Floor(view.RightBound);
        var topBound = (float)Math.Floor(view.TopBound);
        var bottomBound = (float)Math.Floor(view.BottomBound);

        if (player.Position.X >= leftBound && player.Position.X + player.VelocityDeltaX < leftBound + LevelBoundBuffer)
        {
            player.Speed = 0f;
            player.PreviousVelocityX = 0f;
            player.VelocityX = 0f;
            player.Position = new Vector2(leftBound + LevelBoundBuffer, player.Position.Y);
        }

        if (Room.Current is { SignPost: not null, TransitionSave: null })
            rightBound += LevelBoundSignPostExtra;

        if (player.Position.X < rightBound &&
            player.Position.X + player.VelocityDeltaX > rightBound - LevelBoundRightBuffer)
        {
            player.Speed = 0f;
            player.PreviousVelocityX = 0f;
            player.VelocityX = 0f;
            player.Position = new Vector2(rightBound - LevelBoundRightBuffer, player.Position.Y);
        }

        if (player.Action is PlayerAction.Flight or PlayerAction.Climb)
        {
            if (player.VelocityDeltaY < 0f && player.Position.Y >= topBound &&
                player.Position.Y + player.VelocityDeltaY < topBound + LevelBoundBuffer)
            {
                if (player.Action == PlayerAction.Flight)
                    player.Gravity = PlayerNode.ParameterGravityTailsDown;

                player.PreviousVelocityY = 0f;
                player.VelocityY = 0f;
                player.Position = new Vector2(player.Position.X, topBound + LevelBoundBuffer);
            }
        }
        else if (player.Action == PlayerAction.Glide && player.Position.Y < topBound + GlideTopBoundThreshold)
        {
            player.Speed = 0f;
        }

        StageDirector? stage = StageDirector.Current;
        if (stage is null) return false;
        float stageBottom = stage.GetBottomBound(view.Index);
        if (player.AirTimer <= 0 ||
            Math.Floor(player.Position.Y) < Math.Max(bottomBound, (float)Math.Floor(stageBottom)))
            return false;
        player.Kill();
        return true;
    }

    public static void UpdatePosition(PlayerNode player)
    {
        if (player.StickToConvex)
        {
            player.VelocityX = Math.Clamp(player.VelocityX, -ConvexSpeedLimit, ConvexSpeedLimit);
            player.VelocityY = Math.Clamp(player.VelocityY, -ConvexSpeedLimit, ConvexSpeedLimit);
        }

        if (player.IsGrounded)
        {
            player.Position = new Vector2(
                player.Position.X + player.VelocityDeltaX,
                player.Position.Y + player.VelocityDeltaY);
            return;
        }

        float nextVelocityY = player.VelocityY + player.Gravity * player.StepScale;
        player.Position = new Vector2(
            player.Position.X + player.VelocityDeltaX,
            player.Position.Y + MathG.StepDeltaLagging(player.VelocityY, nextVelocityY, player.StepScale));
        player.VelocityY = nextVelocityY;
    }

    public static void SetVelocityDeltaX(PlayerNode player, float distance)
    {
        player.VelocityX = MathG.StepDeltaInverse(player.PreviousVelocityX, distance, player.StepScale);
        player.WallClampedX = true;
    }

    public static void SetVelocityDeltaY(PlayerNode player, float distance)
    {
        player.VelocityY = MathG.StepDeltaInverse(player.PreviousVelocityY, distance, player.StepScale);
        player.WallClampedY = true;
    }

    public static void Land(PlayerNode player)
    {
        player.IsGrounded = true;
        ResetGravity(player);

        switch (player.Action)
        {
            case PlayerAction.HammerDash:
                return;
            case PlayerAction.SpinDash:
                player.VelocityX = 0f;
                return;
            case PlayerAction.Dash:
                player.Speed = player.DashVelocity;
                player.VelocityX = 0f;
                return;
        }

        if (TryBubbleShieldBounce(player)) return;

        if (player.State == PlayerState.Hurt)
            player.Speed = 0f;

        (float low, float high) rotationBounds = PlayerAnimator.GetRotationBounds();
        player.State = PlayerState.Default;
        player.CpuState = CpuState.Main;

        if (player.ShieldState != ShieldState.DoubleSpin)
            player.ShieldState = ShieldState.None;

        player.AirLockFlag = false;
        player.IsJumping = false;
        player.SetPushAnimationBy = null;
        player.ScoreCombo = 0;
        player.VisualAngle = player.Angle > rotationBounds.low && player.Angle < rotationBounds.high
            ? player.Angle
            : 0f;
        player.ClearCarry();

        if (player is { RunOnWater: false, IsForcedRoll: false })
            player.Animation = PlayerAnimation.Move;

        PlayerDropDash.Update(player);
        PlayerHammer.UpdateSpin(player);

        if (player.Action != PlayerAction.HammerDash)
            player.Action = PlayerAction.None;

        if (player.Animation != PlayerAnimation.Spin)
            RestoreNormalHitbox(player);
    }

    public static void ClearSolidPushBy(PlayerNode player, IGameObject instance)
    {
        if (player.SetPushAnimationBy != instance) return;

        if (player.Animation is not (PlayerAnimation.Spin or PlayerAnimation.SpinDash))
            player.Animation = PlayerAnimation.Move;

        player.SetPushAnimationBy = null;
    }

    public static bool ReleaseFromSolid(PlayerNode player, IGameObject instance)
    {
        if (player.OnObject != instance) return false;

        player.IsGrounded = false;
        player.OnObject = null;
        return true;
    }

    public static void ReleaseGlide(PlayerNode player, int frame)
    {
        player.GlideValue = frame;
        player.Animation = PlayerAnimation.GlideFall;
        player.Action = PlayerAction.Glide;
        player.GlideState = GlideState.Fall;
        player.RadiusX = player.RadiusXNormal;
        player.RadiusY = player.RadiusYNormal;
        ResetGravity(player);
    }

    public static void SetVelocity(PlayerNode player)
    {
        player.VelocityX = player.Speed * MathG.Cos(player.Angle);
        player.VelocityY = player.Speed * -MathG.Sin(player.Angle);
    }

    private static bool TryBubbleShieldBounce(PlayerNode player)
    {
        Game game = Game.Current;
        if (game.Session.GetPlayerShield(player.PlayerIndex) != ShieldType.Bubble ||
            player.ShieldState != ShieldState.Active) return false;

        float force = player.IsUnderwater ? BubbleShieldBounceUnderwater : BubbleShieldBounceAir;
        player.VelocityY = force * MathG.Cos(player.Angle);
        player.VelocityX = force * MathG.Sin(player.Angle);
        player.ShieldState = ShieldState.None;
        player.OnObject = null;
        player.IsGrounded = false;

        game.Audio?.PlaySfx(player.Sounds.ShieldBubble2);
        if (player.Shield is { IsAlive: true } bubbleShield)
            bubbleShield.BubbleShieldBounceAnimation();

        return true;
    }

    private static void RestoreNormalHitbox(PlayerNode player)
    {
        float difference = player.RadiusYNormal - player.RadiusY;
        player.Position = Quadrant.FromAngle(player.Angle).ApplyOffset(player.Position, -difference);
        player.RadiusX = player.RadiusXNormal;
        player.RadiusY = player.RadiusYNormal;
    }
}
