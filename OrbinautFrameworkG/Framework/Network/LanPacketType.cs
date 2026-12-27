namespace Framework.Network;

/// <summary>
///     Identifies the payload type of network packet in the LAN multiplayer protocol.
/// </summary>
public enum LanPacketType : byte
{
    None = 0,
    Discover = 1,
    Beacon = 2,
    JoinRequest = 3,
    JoinAccept = 4,
    GameStart = 5,
    TickInput = 6,
    Disconnect = 7,
    LobbyState = 8,
    CharacterSelect = 9,
    ViewSize = 10,
    TickViewSize = 11,
    TickChecksum = 12
}
