using System.Buffers.Binary;
using Framework.Input;

namespace Framework.Network;

/// <summary>
///     Provides allocation-free binary packet serialisation and deserialisation for LAN multiplayer.
/// </summary>
public static class LanPackets
{
    public const uint Magic = 0x42524F47;
    public const int HeaderSize = 5;
    public const int BeaconSize = 16;
    public const int JoinRequestSize = 10;
    public const int JoinAcceptSize = 23;
    public const int LobbyStateSize = 18;
    public const int CharacterSelectSize = 7;
    public const int ViewSizeSize = 10;
    public const int TickViewSizeSize = 14;
    public const int TickChecksumSize = 18;
    public const int GameStartSize = 38;
    public const int TickInputSize = 34;

    /// <summary>
    ///     Gets the expected fixed byte size for a given packet type.
    /// </summary>
    /// <param name="type">The packet type.</param>
    /// <returns>The fixed size in bytes, or 0 if unknown.</returns>
    public static int GetPacketSize(LanPacketType type) => type switch
    {
        LanPacketType.Discover => HeaderSize,
        LanPacketType.Beacon => BeaconSize,
        LanPacketType.JoinRequest => JoinRequestSize,
        LanPacketType.JoinAccept => JoinAcceptSize,
        LanPacketType.LobbyState => LobbyStateSize,
        LanPacketType.CharacterSelect => CharacterSelectSize,
        LanPacketType.ViewSize => ViewSizeSize,
        LanPacketType.TickViewSize => TickViewSizeSize,
        LanPacketType.TickChecksum => TickChecksumSize,
        LanPacketType.GameStart => GameStartSize,
        LanPacketType.TickInput => TickInputSize,
        LanPacketType.Disconnect => HeaderSize,
        _ => 0
    };

    public static bool TryReadHeader(ReadOnlySpan<byte> source, out LanPacketType type)
    {
        type = LanPacketType.None;
        if (source.Length < HeaderSize) return false;

        uint magic = BinaryPrimitives.ReadUInt32LittleEndian(source[..4]);
        if (magic != Magic) return false;

        type = (LanPacketType)source[4];
        return true;
    }

    public static int WriteDiscover(Span<byte> destination)
    {
        if (destination.Length < HeaderSize) return 0;
        WriteHeader(destination, LanPacketType.Discover);
        return HeaderSize;
    }

    public static int WriteBeacon(Span<byte> destination, ushort port, int tickRate, int stageIndex, byte character)
    {
        if (destination.Length < BeaconSize) return 0;
        WriteHeader(destination, LanPacketType.Beacon);
        BinaryPrimitives.WriteUInt16LittleEndian(destination.Slice(5, 2), port);
        BinaryPrimitives.WriteInt32LittleEndian(destination.Slice(7, 4), tickRate);
        BinaryPrimitives.WriteInt32LittleEndian(destination.Slice(11, 4), stageIndex);
        destination[15] = character;
        return BeaconSize;
    }

    public static bool TryReadBeacon(ReadOnlySpan<byte> source, out ushort port, out int tickRate, out int stageIndex,
        out byte character)
    {
        port = 0;
        tickRate = 0;
        stageIndex = 0;
        character = 0;

        if (!TryReadExpectedHeader(source, BeaconSize, LanPacketType.Beacon)) return false;

        port = BinaryPrimitives.ReadUInt16LittleEndian(source.Slice(5, 2));
        tickRate = BinaryPrimitives.ReadInt32LittleEndian(source.Slice(7, 4));
        stageIndex = BinaryPrimitives.ReadInt32LittleEndian(source.Slice(11, 4));
        character = source[15];
        return true;
    }

    public static int WriteJoinRequest(Span<byte> destination, byte character, LanViewSize viewSize)
    {
        if (destination.Length < JoinRequestSize) return 0;
        WriteHeader(destination, LanPacketType.JoinRequest);
        destination[5] = character;
        WriteViewSizeFields(destination.Slice(6, 4), viewSize);
        return JoinRequestSize;
    }

    public static bool TryReadJoinRequest(ReadOnlySpan<byte> source, out byte character, out LanViewSize viewSize)
    {
        character = 0;
        viewSize = default;
        if (!TryReadExpectedHeader(source, JoinRequestSize, LanPacketType.JoinRequest)) return false;

        character = source[5];
        viewSize = ReadViewSizeFields(source.Slice(6, 4));
        return true;
    }

    public static int WriteJoinAccept(
        Span<byte> destination,
        byte assignedIndex,
        int stageIndex,
        int tickRate,
        int seed,
        byte slotMask,
        byte slot0,
        byte slot1,
        byte slot2,
        byte slot3)
    {
        if (destination.Length < JoinAcceptSize) return 0;
        WriteHeader(destination, LanPacketType.JoinAccept);
        destination[5] = assignedIndex;
        BinaryPrimitives.WriteInt32LittleEndian(destination.Slice(6, 4), stageIndex);
        BinaryPrimitives.WriteInt32LittleEndian(destination.Slice(10, 4), tickRate);
        BinaryPrimitives.WriteInt32LittleEndian(destination.Slice(14, 4), seed);
        destination[18] = slotMask;
        destination[19] = slot0;
        destination[20] = slot1;
        destination[21] = slot2;
        destination[22] = slot3;
        return JoinAcceptSize;
    }

    public static bool TryReadJoinAccept(
        ReadOnlySpan<byte> source,
        out byte assignedIndex,
        out int stageIndex,
        out int tickRate,
        out int seed,
        out byte slotMask,
        out byte slot0,
        out byte slot1,
        out byte slot2,
        out byte slot3)
    {
        assignedIndex = 0;
        stageIndex = 0;
        tickRate = 0;
        seed = 0;
        slotMask = 0;
        slot0 = 0;
        slot1 = 0;
        slot2 = 0;
        slot3 = 0;

        if (!TryReadExpectedHeader(source, JoinAcceptSize, LanPacketType.JoinAccept)) return false;

        assignedIndex = source[5];
        stageIndex = BinaryPrimitives.ReadInt32LittleEndian(source.Slice(6, 4));
        tickRate = BinaryPrimitives.ReadInt32LittleEndian(source.Slice(10, 4));
        seed = BinaryPrimitives.ReadInt32LittleEndian(source.Slice(14, 4));
        slotMask = source[18];
        slot0 = source[19];
        slot1 = source[20];
        slot2 = source[21];
        slot3 = source[22];
        return true;
    }

    public static int WriteLobbyState(
        Span<byte> destination,
        int stageIndex,
        int tickRate,
        byte slotMask,
        byte slot0,
        byte slot1,
        byte slot2,
        byte slot3)
    {
        if (destination.Length < LobbyStateSize) return 0;
        WriteHeader(destination, LanPacketType.LobbyState);
        BinaryPrimitives.WriteInt32LittleEndian(destination.Slice(5, 4), stageIndex);
        BinaryPrimitives.WriteInt32LittleEndian(destination.Slice(9, 4), tickRate);
        destination[13] = slotMask;
        destination[14] = slot0;
        destination[15] = slot1;
        destination[16] = slot2;
        destination[17] = slot3;
        return LobbyStateSize;
    }

    public static bool TryReadLobbyState(
        ReadOnlySpan<byte> source,
        out int stageIndex,
        out int tickRate,
        out byte slotMask,
        out byte slot0,
        out byte slot1,
        out byte slot2,
        out byte slot3)
    {
        stageIndex = 0;
        tickRate = 0;
        slotMask = 0;
        slot0 = 0;
        slot1 = 0;
        slot2 = 0;
        slot3 = 0;

        if (!TryReadExpectedHeader(source, LobbyStateSize, LanPacketType.LobbyState)) return false;

        stageIndex = BinaryPrimitives.ReadInt32LittleEndian(source.Slice(5, 4));
        tickRate = BinaryPrimitives.ReadInt32LittleEndian(source.Slice(9, 4));
        slotMask = source[13];
        slot0 = source[14];
        slot1 = source[15];
        slot2 = source[16];
        slot3 = source[17];
        return true;
    }

    public static int WriteCharacterSelect(Span<byte> destination, byte slotIndex, byte character)
    {
        if (destination.Length < CharacterSelectSize) return 0;
        WriteHeader(destination, LanPacketType.CharacterSelect);
        destination[5] = slotIndex;
        destination[6] = character;
        return CharacterSelectSize;
    }

    public static bool TryReadCharacterSelect(ReadOnlySpan<byte> source, out byte slotIndex, out byte character)
    {
        slotIndex = 0;
        character = 0;

        if (!TryReadExpectedHeader(source, CharacterSelectSize, LanPacketType.CharacterSelect)) return false;

        slotIndex = source[5];
        character = source[6];
        return true;
    }

    public static int WriteViewSize(Span<byte> destination, byte slotIndex, LanViewSize viewSize)
    {
        if (destination.Length < ViewSizeSize) return 0;
        WriteHeader(destination, LanPacketType.ViewSize);
        destination[5] = slotIndex;
        WriteViewSizeFields(destination.Slice(6, 4), viewSize);
        return ViewSizeSize;
    }

    public static bool TryReadViewSize(ReadOnlySpan<byte> source, out byte slotIndex, out LanViewSize viewSize)
    {
        slotIndex = 0;
        viewSize = default;

        if (!TryReadExpectedHeader(source, ViewSizeSize, LanPacketType.ViewSize)) return false;

        slotIndex = source[5];
        viewSize = ReadViewSizeFields(source.Slice(6, 4));
        return true;
    }

    public static int WriteGameStart(
        Span<byte> destination,
        int stageIndex,
        int seed,
        int tickRate,
        byte playerCount,
        byte slot0,
        byte slot1,
        byte slot2,
        byte slot3,
        ReadOnlySpan<LanViewSize> slotViewSizes)
    {
        if (destination.Length < GameStartSize || slotViewSizes.Length < LanSession.MaxPlayers) return 0;
        WriteHeader(destination, LanPacketType.GameStart);
        BinaryPrimitives.WriteInt32LittleEndian(destination.Slice(5, 4), stageIndex);
        BinaryPrimitives.WriteInt32LittleEndian(destination.Slice(9, 4), seed);
        BinaryPrimitives.WriteInt32LittleEndian(destination.Slice(13, 4), tickRate);
        destination[17] = playerCount;
        destination[18] = slot0;
        destination[19] = slot1;
        destination[20] = slot2;
        destination[21] = slot3;
        for (var i = 0; i < LanSession.MaxPlayers; i++)
            WriteViewSizeFields(destination.Slice(22 + i * 4, 4), slotViewSizes[i]);
        return GameStartSize;
    }

    public static bool TryReadGameStart(
        ReadOnlySpan<byte> source,
        out int stageIndex,
        out int seed,
        out int tickRate,
        out byte playerCount,
        out byte slot0,
        out byte slot1,
        out byte slot2,
        out byte slot3,
        Span<LanViewSize> slotViewSizes)
    {
        stageIndex = 0;
        seed = 0;
        tickRate = 0;
        playerCount = 0;
        slot0 = 0;
        slot1 = 0;
        slot2 = 0;
        slot3 = 0;

        if (slotViewSizes.Length < LanSession.MaxPlayers ||
            !TryReadExpectedHeader(source, GameStartSize, LanPacketType.GameStart))
            return false;

        stageIndex = BinaryPrimitives.ReadInt32LittleEndian(source.Slice(5, 4));
        seed = BinaryPrimitives.ReadInt32LittleEndian(source.Slice(9, 4));
        tickRate = BinaryPrimitives.ReadInt32LittleEndian(source.Slice(13, 4));
        playerCount = source[17];
        slot0 = source[18];
        slot1 = source[19];
        slot2 = source[20];
        slot3 = source[21];
        for (var i = 0; i < LanSession.MaxPlayers; i++)
            slotViewSizes[i] = ReadViewSizeFields(source.Slice(22 + i * 4, 4));
        return true;
    }

    public static int WriteTickInput(
        Span<byte> destination,
        uint tick,
        byte playerIndex,
        InputFrame current,
        InputFrame previous1,
        InputFrame previous2)
    {
        if (destination.Length < TickInputSize) return 0;
        WriteHeader(destination, LanPacketType.TickInput);
        BinaryPrimitives.WriteUInt32LittleEndian(destination.Slice(5, 4), tick);
        destination[9] = playerIndex;
        WriteInputFrameFields(destination.Slice(10, 8), current);
        WriteInputFrameFields(destination.Slice(18, 8), previous1);
        WriteInputFrameFields(destination.Slice(26, 8), previous2);
        return TickInputSize;
    }

    public static bool TryReadTickInput(
        ReadOnlySpan<byte> source,
        out uint tick,
        out byte playerIndex,
        out InputFrame current,
        out InputFrame previous1,
        out InputFrame previous2)
    {
        tick = 0;
        playerIndex = 0;
        current = default;
        previous1 = default;
        previous2 = default;

        if (!TryReadExpectedHeader(source, TickInputSize, LanPacketType.TickInput)) return false;

        tick = BinaryPrimitives.ReadUInt32LittleEndian(source.Slice(5, 4));
        playerIndex = source[9];
        current = ReadInputFrameFields(source.Slice(10, 8));
        previous1 = ReadInputFrameFields(source.Slice(18, 8));
        previous2 = ReadInputFrameFields(source.Slice(26, 8));
        return true;
    }

    public static int WriteTickViewSize(Span<byte> destination, uint tick, byte playerIndex, LanViewSize viewSize)
    {
        if (destination.Length < TickViewSizeSize) return 0;
        WriteHeader(destination, LanPacketType.TickViewSize);
        BinaryPrimitives.WriteUInt32LittleEndian(destination.Slice(5, 4), tick);
        destination[9] = playerIndex;
        WriteViewSizeFields(destination.Slice(10, 4), viewSize);
        return TickViewSizeSize;
    }

    public static bool TryReadTickViewSize(
        ReadOnlySpan<byte> source,
        out uint tick,
        out byte playerIndex,
        out LanViewSize viewSize)
    {
        tick = 0;
        playerIndex = 0;
        viewSize = default;

        if (!TryReadExpectedHeader(source, TickViewSizeSize, LanPacketType.TickViewSize)) return false;

        tick = BinaryPrimitives.ReadUInt32LittleEndian(source.Slice(5, 4));
        playerIndex = source[9];
        viewSize = ReadViewSizeFields(source.Slice(10, 4));
        return true;
    }

    public static int WriteTickChecksum(Span<byte> destination, uint tick, byte playerIndex, ulong checksum)
    {
        if (destination.Length < TickChecksumSize) return 0;
        WriteHeader(destination, LanPacketType.TickChecksum);
        BinaryPrimitives.WriteUInt32LittleEndian(destination.Slice(5, 4), tick);
        destination[9] = playerIndex;
        BinaryPrimitives.WriteUInt64LittleEndian(destination.Slice(10, 8), checksum);
        return TickChecksumSize;
    }

    public static bool TryReadTickChecksum(
        ReadOnlySpan<byte> source,
        out uint tick,
        out byte playerIndex,
        out ulong checksum)
    {
        tick = 0;
        playerIndex = 0;
        checksum = 0;

        if (!TryReadExpectedHeader(source, TickChecksumSize, LanPacketType.TickChecksum)) return false;

        tick = BinaryPrimitives.ReadUInt32LittleEndian(source.Slice(5, 4));
        playerIndex = source[9];
        checksum = BinaryPrimitives.ReadUInt64LittleEndian(source.Slice(10, 8));
        return true;
    }

    public static int WriteDisconnect(Span<byte> destination)
    {
        if (destination.Length < HeaderSize) return 0;
        WriteHeader(destination, LanPacketType.Disconnect);
        return HeaderSize;
    }

    private static void WriteHeader(Span<byte> destination, LanPacketType type)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(destination[..4], Magic);
        destination[4] = (byte)type;
    }

    private static void WriteViewSizeFields(Span<byte> destination, LanViewSize viewSize)
    {
        BinaryPrimitives.WriteUInt16LittleEndian(destination[..2], viewSize.Width);
        BinaryPrimitives.WriteUInt16LittleEndian(destination.Slice(2, 2), viewSize.Height);
    }

    private static LanViewSize ReadViewSizeFields(ReadOnlySpan<byte> source) =>
        new(
            BinaryPrimitives.ReadUInt16LittleEndian(source[..2]),
            BinaryPrimitives.ReadUInt16LittleEndian(source.Slice(2, 2)));

    private static void WriteInputFrameFields(Span<byte> destination, InputFrame input)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(destination[..4], input.Down);
        BinaryPrimitives.WriteUInt32LittleEndian(destination.Slice(4, 4), input.Press);
    }

    private static InputFrame ReadInputFrameFields(ReadOnlySpan<byte> source) =>
        new(
            BinaryPrimitives.ReadUInt32LittleEndian(source[..4]),
            BinaryPrimitives.ReadUInt32LittleEndian(source.Slice(4, 4)));

    private static bool TryReadExpectedHeader(ReadOnlySpan<byte> source, int minSize, LanPacketType expectedType) =>
        source.Length >= minSize && TryReadHeader(source, out LanPacketType type) && type == expectedType;
}
