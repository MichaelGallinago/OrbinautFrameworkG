using System.Globalization;
using System.Text;
using Framework.Player;
using Framework.Rooms;
using Godot;

namespace Framework.Network;

/// <summary>
///     Computes deterministic simulation state checksums for lockstep desync detection.
/// </summary>
public static class LanStateChecksum
{
    private const ulong FnvOffsetBasis = 14695981039346656037UL;
    private const ulong FnvPrime = 1099511628211UL;

    /// <summary>
    ///     Computes a 64-bit FNV-1a checksum across core simulation and player state.
    /// </summary>
    public static ulong Compute(Game game)
    {
        ulong hash = FnvOffsetBasis;

        hash = MixInt32(hash, game.FrameCounter);
        hash = MixInt32(hash, (int)game.State);
        hash = MixInt32(hash, NormalizeFloatBits(game.OscillationAngle));

        hash = MixInt32(hash, game.Session.ScoreCount);
        hash = MixInt32(hash, game.Session.LifeCount);
        hash = MixInt32(hash, game.Session.PlayerRings);
        hash = MixInt32(hash, game.Session.RingSpillCounter);
        hash = MixInt32(hash, game.Session.EmeraldCount);

        if (!Room.HasCurrent) return hash;

        Room room = Room.Current;
        hash = MixInt32(hash, room.ObjectCount);
        hash = MixInt32(hash, room.ActiveObjectCount);
        hash = MixInt32(hash, room.PlayerCount);
        hash = MixInt32(hash, NormalizeFloatBits(room.EndBound));
        hash = MixInt32(hash, room.WaterLevel.HasValue ? 1 : 0);
        if (room.WaterLevel.HasValue)
            hash = MixInt32(hash, NormalizeFloatBits(room.WaterLevel.Value));

        foreach (PlayerNode player in room.Players)
            hash = MixPlayer(hash, player);

        return hash;
    }

#if TOOLS
    /// <summary>
    ///     Logs detailed simulation state to the console when a lockstep checksum mismatch is detected.
    /// </summary>
    public static void LogDesyncDiagnostics(
        Game game,
        uint tick,
        int remotePlayerIndex,
        ulong localChecksum,
        ulong remoteChecksum)
    {
        var sb = new StringBuilder(512);
        sb.AppendLine(string.Format(
            CultureInfo.InvariantCulture,
            "[LanLockstep] DESYNC at tick {0}: role={1}, localSlot={2}, remoteSlot={3}, " +
            "local=0x{4:X16}, remote=0x{5:X16}",
            tick,
            LanSession.Role,
            LanSession.LocalPlayerIndex,
            remotePlayerIndex,
            localChecksum,
            remoteChecksum));

        sb.AppendLine(string.Format(
            CultureInfo.InvariantCulture,
            "  Core: frame={0}, state={1}, oscAngle={2:R} (0x{3:X8}), score={4}, lives={5}, " +
            "rings={6}, spill={7}, emeralds={8}",
            game.FrameCounter,
            game.State,
            game.OscillationAngle,
            NormalizeFloatBits(game.OscillationAngle),
            game.Session.ScoreCount,
            game.Session.LifeCount,
            game.Session.PlayerRings,
            game.Session.RingSpillCounter,
            game.Session.EmeraldCount));

        if (Room.HasCurrent)
        {
            Room room = Room.Current;
            sb.AppendLine(string.Format(
                CultureInfo.InvariantCulture,
                "  Room: objects={0}, active={1}, players={2}, endBound={3:R} (0x{4:X8}), waterLevel={5}",
                room.ObjectCount,
                room.ActiveObjectCount,
                room.PlayerCount,
                room.EndBound,
                NormalizeFloatBits(room.EndBound),
                room.WaterLevel.HasValue
                    ? string.Format(
                        CultureInfo.InvariantCulture,
                        "{0:R} (0x{1:X8})",
                        room.WaterLevel.Value,
                        NormalizeFloatBits(room.WaterLevel.Value))
                    : "null"));

            foreach (PlayerNode player in room.Players)
                sb.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "  Player[{0}] type={1}: pos=({2:R} [0x{3:X8}], {4:R} [0x{5:X8}]), " +
                    "vel=({6:R} [0x{7:X8}], {8:R} [0x{9:X8}]), spd={10:R} [0x{11:X8}], " +
                    "ang={12:R} [0x{13:X8}], state={14}, action={15}, facing={16}, ground={17}, " +
                    "jump={18}, water={19}, death={20}, shield={21}, lock={22}, inv={23}",
                    player.PlayerIndex,
                    player.PlayerType,
                    player.Position.X,
                    NormalizeFloatBits(player.Position.X),
                    player.Position.Y,
                    NormalizeFloatBits(player.Position.Y),
                    player.VelocityX,
                    NormalizeFloatBits(player.VelocityX),
                    player.VelocityY,
                    NormalizeFloatBits(player.VelocityY),
                    player.Speed,
                    NormalizeFloatBits(player.Speed),
                    player.Angle,
                    NormalizeFloatBits(player.Angle),
                    player.State,
                    player.Action,
                    player.Facing,
                    player.IsGrounded,
                    player.IsJumping,
                    player.IsUnderwater,
                    player.DeathState,
                    player.ShieldState,
                    player.GroundLockTimer,
                    player.InvincibilityFrames));
        }

        GD.PrintErr(sb.ToString());
    }
#endif

    private static ulong MixPlayer(ulong hash, PlayerNode player)
    {
        hash = MixInt32(hash, player.PlayerIndex);
        hash = MixInt32(hash, (int)player.PlayerType);
        hash = MixInt32(hash, NormalizeFloatBits(player.Position.X));
        hash = MixInt32(hash, NormalizeFloatBits(player.Position.Y));
        hash = MixInt32(hash, NormalizeFloatBits(player.VelocityX));
        hash = MixInt32(hash, NormalizeFloatBits(player.VelocityY));
        hash = MixInt32(hash, NormalizeFloatBits(player.Speed));
        hash = MixInt32(hash, NormalizeFloatBits(player.Angle));
        hash = MixInt32(hash, (int)player.State);
        hash = MixInt32(hash, (int)player.Action);
        hash = MixInt32(hash, player.Facing);
        hash = MixInt32(hash, player.IsGrounded ? 1 : 0);
        hash = MixInt32(hash, player.IsJumping ? 1 : 0);
        hash = MixInt32(hash, player.IsUnderwater ? 1 : 0);
        hash = MixInt32(hash, (int)player.DeathState);
        hash = MixInt32(hash, (int)player.ShieldState);
        hash = MixInt32(hash, player.GroundLockTimer);
        return MixInt32(hash, player.InvincibilityFrames);
    }

    private static int NormalizeFloatBits(float value) =>
        value == 0f ? 0 : BitConverter.SingleToInt32Bits(value);

    private static ulong MixInt32(ulong hash, int value)
    {
        var bits = (uint)value;
        hash = (hash ^ (bits & 0xFFu)) * FnvPrime;
        hash = (hash ^ ((bits >> 8) & 0xFFu)) * FnvPrime;
        hash = (hash ^ ((bits >> 16) & 0xFFu)) * FnvPrime;
        return (hash ^ ((bits >> 24) & 0xFFu)) * FnvPrime;
    }
}
