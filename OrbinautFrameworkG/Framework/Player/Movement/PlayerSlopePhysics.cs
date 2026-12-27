using Framework.Player.Enums;
using Framework.Utilities;

namespace Framework.Player.Movement;

/// <summary>
///     Applies slope gravity resistance and low-speed slope repulsion on grounded terrain.
/// </summary>
public static class PlayerSlopePhysics
{
    private const float SlopeGravityFactor = 0.125f;
    private const float SlopeGravityThreshold = 0.05078125f;
    private const float AlignedRollFactor = 0.078125f;
    private const float OpposedRollFactor = 0.3125f;
    private const float MinCeilingAngle = 135f * MathG.DegreesToRadians;
    private const float MaxCeilingAngle = 225f * MathG.DegreesToRadians;
    private const int RepelLockTimer = 30;
    private const float RepelSpeedThreshold = 2.5f;
    private const float RepelNudge = 0.5f;
    private const float GentleSlopeAngle = 24f * MathG.AngleIncrement;
    private const float SteepSlopeAngle = 48f * MathG.AngleIncrement;

    public static void UpdateResist(PlayerNode player)
    {
        PlayerAction action = player.Action;
        if (action is PlayerAction.HammerDash or PlayerAction.Dash) return;

        float angle = player.Angle;
        if (angle is >= MinCeilingAngle and < MaxCeilingAngle) return;

        float slopeGravity = SlopeGravityFactor * MathG.Sin(angle);
        if (player.Speed != 0f ||
            (Game.Current.Rules.PlayerPhysics >= PhysicsSet.S3 &&
             Math.Abs(slopeGravity) > SlopeGravityThreshold))
            player.Speed -= slopeGravity * player.StepScale;
    }

    public static void UpdateResistRoll(PlayerNode player)
    {
        float angle = player.Angle;
        if (angle is >= MinCeilingAngle and < MaxCeilingAngle) return;

        float slopeGravity = MathG.Sin(angle);
        float factor = Math.Sign(player.Speed) == Math.Sign(slopeGravity) ? AlignedRollFactor : OpposedRollFactor;
        player.Speed -= factor * slopeGravity * player.StepScale;
    }

    public static void UpdateRepel(PlayerNode player)
    {
        if (player.StickToConvex) return;

        if (player.GroundLockTimer > 0)
        {
            if (Game.Current.AdvanceBaseStep)
                player.GroundLockTimer--;
            return;
        }

        if (Math.Abs(player.Speed) >= RepelSpeedThreshold) return;

        float angle = player.Angle;
        if (Game.Current.Rules.PlayerPhysics < PhysicsSet.S3)
        {
            if (Quadrant.FromAngle(angle) == Quadrant.Down) return;

            player.Speed = 0f;
            player.GroundLockTimer = RepelLockTimer;
            player.IsGrounded = false;
            return;
        }

        switch (angle)
        {
            case <= GentleSlopeAngle or > MathF.Tau - GentleSlopeAngle: return;
            case > SteepSlopeAngle and <= MathF.Tau - SteepSlopeAngle:
                player.IsGrounded = false;
                break;
            default:
                player.Speed += angle < MathF.PI ? -RepelNudge : RepelNudge;
                break;
        }

        player.GroundLockTimer = RepelLockTimer;
    }
}
