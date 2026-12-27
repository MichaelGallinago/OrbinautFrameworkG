using Framework.Player.Enums;

namespace Framework.Player;

/// <summary>
///     Calculates acceleration, deceleration, friction, and jump parameters based on player state and environment.
/// </summary>
public static class PlayerParameters
{
    private const float DryKnucklesJumpVelocity = -6f;
    private const float UnderwaterKnucklesJumpVelocity = -3f;
    private const float HighSpeedAcceleration = 0.09375f;
    private const float HighSpeedAirAcceleration = 0.1875f;
    private const float HighSpeedFriction = 0.09375f;
    private const float HighSpeedRollFriction = 0.046875f;
    private const float HighSpeedTopSpeed = 12f;
    private const float LegacyTailsRollDecelerationFactor = 0.25f;
    private const float SuperSkRollFriction = 0.0234375f;

    private static readonly MovementParameters DryNormal = new(
        0.015625f, 1f, 0.046875f, 0.09375f,
        0.5f, 0.125f, 0.046875f, 0.0234375f,
        6f, -4f, -6.5f);

    private static readonly MovementParameters DrySuperSonic = new(
        0.046875f, 2f, 0.1875f, 0.375f,
        1f, 0.125f, 0.046875f, 0.09375f,
        10f, -4f, -8f);

    private static readonly MovementParameters DrySuperOther = new(
        0.046875f, 2f, 0.09375f, 0.1875f,
        0.75f, 0.125f, 0.046875f, 0.0234375f,
        8f, -4f, -6.5f);

    private static readonly MovementParameters UnderwaterNormal = new(
        0.015625f, 1f, 0.0234375f, 0.046875f,
        0.25f, 0.125f, 0.0234375f, 0.01171875f,
        3f, -2f, -3.5f);

    private static readonly MovementParameters UnderwaterSuperSonic = new(
        0.046875f, 2f, 0.09375f, 0.1875f,
        0.5f, 0.125f, 0.046875f, 0.046875f,
        5f, -2f, -3.5f);

    private static readonly MovementParameters UnderwaterSuperOther = new(
        0.046875f, 2f, 0.046875f, 0.09375f,
        0.375f, 0.125f, 0.046875f, 0.0234375f,
        4f, -2f, -3.5f);

    public static void Update(PlayerNode player)
    {
        Game game = Game.Current;
        bool isSuper = player.SuperTimer > 0;
        bool isSonic = player.PlayerType == PlayerCharacter.Sonic;

        MovementParameters preset = (player.IsUnderwater, isSuper, isSonic) switch
        {
            (false, false, _) => DryNormal,
            (false, true, true) => DrySuperSonic,
            (false, true, false) => DrySuperOther,
            (true, false, _) => UnderwaterNormal,
            (true, true, true) => UnderwaterSuperSonic,
            (true, true, false) => UnderwaterSuperOther
        };

        ApplyPreset(player, preset);

        if (player.PlayerType == PlayerCharacter.Knuckles)
            player.JumpVelocity = player.IsUnderwater ? UnderwaterKnucklesJumpVelocity : DryKnucklesJumpVelocity;

        if (player is { IsUnderwater: false, ItemSpeedTimer: > 0 })
        {
            player.Acceleration = HighSpeedAcceleration;
            player.AirAcceleration = HighSpeedAirAcceleration;
            player.Friction = HighSpeedFriction;
            player.RollFriction = HighSpeedRollFriction;
            player.TopSpeed = HighSpeedTopSpeed;
        }

        if (game.Rules.PlayerPhysics < PhysicsSet.SK)
        {
            if (player.PlayerType == PlayerCharacter.Tails)
                player.RollDeceleration = player.Deceleration * LegacyTailsRollDecelerationFactor;
        }
        else if (isSuper)
        {
            player.RollFriction = SuperSkRollFriction;
        }
    }

    private static void ApplyPreset(PlayerNode player, MovementParameters preset)
    {
        player.GlideAcceleration = preset.GlideAcceleration;
        player.ClimbAcceleration = preset.ClimbAcceleration;
        player.Acceleration = preset.Acceleration;
        player.AirAcceleration = preset.AirAcceleration;
        player.Deceleration = preset.Deceleration;
        player.RollDeceleration = preset.RollDeceleration;
        player.Friction = preset.Friction;
        player.RollFriction = preset.RollFriction;
        player.TopSpeed = preset.TopSpeed;
        player.JumpMinVelocity = preset.JumpMinVelocity;
        player.JumpVelocity = preset.JumpVelocity;
    }

    private readonly record struct MovementParameters(
        float GlideAcceleration,
        float ClimbAcceleration,
        float Acceleration,
        float AirAcceleration,
        float Deceleration,
        float RollDeceleration,
        float Friction,
        float RollFriction,
        float TopSpeed,
        float JumpMinVelocity,
        float JumpVelocity);
}
