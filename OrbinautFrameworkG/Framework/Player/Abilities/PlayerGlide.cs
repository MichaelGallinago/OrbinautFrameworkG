using Framework.Input;
using Framework.Player.Effects;
using Framework.Player.Enums;
using Framework.Rooms;
using Framework.Utilities;

namespace Framework.Player.Abilities;

public static class PlayerGlide
{
    private const float AngleIncrementStep = 2f * MathG.AngleIncrement;
    private const float SnapEpsilon = 1e-4f;
    private const float GlideGravity = 0.125f;
    private const float SlideFriction = 0.09375f;
    private const float LowSpeedIncrement = 0.03125f;
    private const float TargetFallSpeed = 0.5f;
    private const float ReleaseVelocityMultiplier = 0.25f;
    private const float LowSpeedThreshold = 4f;
    private const float SpeedCap = 24f;
    private const int DustSpawnInterval = 4;
    private const int SlideSoundInterval = 8;
    private const int GroundLockTimer = 16;

    public static void Update(PlayerNode player)
    {
        if (!player.IsTrueGlide()) return;

        bool inputDownAny = player.InputDownActionAny();

        switch (player.GlideState)
        {
            case GlideState.Air:
                UpdateAir(player, inputDownAny);
                break;

            case GlideState.Ground:
                UpdateGround(player, inputDownAny);
                break;
        }
    }

    private static void UpdateAir(PlayerNode player, bool inputDownAny)
    {
        AccelerateGlideSpeed(player);
        SteerGlideAngle(player);

        player.Facing = Math.Abs(player.GlideAngle) < MathG.QuarterCircle ? -1 : 1;
        player.VelocityX = player.Speed * -MathG.Cos(player.GlideAngle);

        player.Gravity = player.VelocityY < TargetFallSpeed ? GlideGravity : -GlideGravity;

        if (inputDownAny) return;
        player.VelocityX *= ReleaseVelocityMultiplier;
        player.ReleaseGlide(0);
    }

    private static void AccelerateGlideSpeed(PlayerNode player)
    {
        if (player.Speed >= LowSpeedThreshold)
        {
            if (player.GlideAngle.IsExactlyEqual(0f) || player.GlideAngle.IsExactlyEqual(MathF.PI))
                player.Speed = Math.Min(player.Speed + player.GlideAcceleration * player.StepScale, SpeedCap);
        }
        else
        {
            player.Speed += LowSpeedIncrement * player.StepScale;
        }
    }

    private static void SteerGlideAngle(PlayerNode player)
    {
        float angleStep = AngleIncrementStep * player.StepScale;

        if (!player.GlideAngle.IsExactlyEqual(0f) && player.InputDown.IsDown(InputAction.Left))
        {
            if (player.GlideAngle > 0f)
                player.GlideAngle = -player.GlideAngle;

            player.GlideAngle = MoveGlideAngleToward(player.GlideAngle, 0f, angleStep);
        }
        else if (!player.GlideAngle.IsExactlyEqual(MathF.PI) && player.InputDown.IsDown(InputAction.Right))
        {
            if (player.GlideAngle < 0f)
                player.GlideAngle = -player.GlideAngle;

            player.GlideAngle = MoveGlideAngleToward(player.GlideAngle, MathF.PI, angleStep);
        }
        else if (!player.GlideAngle.IsExactlyEqual(0f) && !player.GlideAngle.IsExactlyEqual(MathF.PI))
        {
            float target = player.GlideAngle < 0f ? 0f : MathF.PI;
            player.GlideAngle = MoveGlideAngleToward(player.GlideAngle, target, angleStep);
        }
    }

    private static float MoveGlideAngleToward(float current, float target, float step)
    {
        float next = MathG.MoveToward(current, target, step);
        return MathF.Abs(target - next) < SnapEpsilon ? target : next;
    }

    private static void UpdateGround(PlayerNode player, bool inputDownAny)
    {
        Game game = Game.Current;

        player.VelocityX = inputDownAny
            ? MathG.MoveToward(player.VelocityX, 0f, SlideFriction * player.StepScale)
            : 0f;

        if (player.VelocityX == 0f)
        {
            player.Land();
            player.Animation = PlayerAnimation.GlideGround;
            player.GroundLockTimer = GroundLockTimer;
            player.Speed = 0f;
            player.Animator?.RestoreFrame(1);

            return;
        }

        if (game.AdvanceBaseStep && player.GlideValue % DustSpawnInterval == 0)
            Room.Current.SpawnObject<SkidDust>(player.SkidDustPrefab, player.Position.X,
                player.Position.Y + player.RadiusY);

        if (game.AdvanceBaseStep && player.GlideValue > 0 && player.GlideValue % SlideSoundInterval == 0)
            game.Audio?.PlaySfx(player.Sounds.Slide);

        if (game.AdvanceBaseStep)
            player.GlideValue++;
    }
}
