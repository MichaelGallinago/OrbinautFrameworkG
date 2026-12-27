using System.Net;
using Framework.Core;
using Framework.Player.Enums;
using Godot;

namespace Framework.Network;

/// <summary>
///     Identifies the network role of this instance.
/// </summary>
public enum LanRole
{
    None,
    Host,
    Client
}

/// <summary>
///     Identifies the session handshake and connection state.
/// </summary>
public enum LanState
{
    Idle,
    Hosting,
    Searching,
    Connected,
    InGame
}

/// <summary>
///     Manages active session configuration, player roles, tick rate, and peer endpoints.
/// </summary>
public static class LanSession
{
    public const int DefaultPort = 24680;
    public const int DiscoveryBeaconPort = DefaultPort + 1;
    public const int MaxPlayers = 4;
    public const int MaxViewDimension = 4096;

    private const int DefaultStageIndex = 2;
    private const int DefaultRandomSeed = 1337;
    private const int DefaultHostTickRate = 60;

    public static readonly LanViewSize DefaultViewSize = new(
        (ushort)AspectRatio.ReferenceResolution.X,
        (ushort)AspectRatio.ReferenceResolution.Y);

    private static readonly bool[] SlotConnected = new bool[MaxPlayers];

    private static readonly PlayerCharacter[] SlotCharacters =
    [
        PlayerCharacter.Sonic,
        PlayerCharacter.Tails,
        PlayerCharacter.Knuckles,
        PlayerCharacter.Amy
    ];

    private static readonly LanViewSize[] SlotViewSizes = CreateDefaultSlotViewSizes();

    private static readonly IPEndPoint?[] ClientEndPoints = new IPEndPoint?[MaxPlayers];

    /// <summary>
    ///     Current transport provider (LAN or Steam SDR).
    /// </summary>
    public static NetworkMode Mode { get; set; } = NetworkMode.Lan;

    /// <summary>
    ///     Network role of this machine.
    /// </summary>
    public static LanRole Role { get; set; } = LanRole.None;

    /// <summary>
    ///     Connection lifecycle state.
    /// </summary>
    public static LanState State { get; set; } = LanState.Idle;

    /// <summary>
    ///     Whether a multiplayer match is actively in gameplay.
    /// </summary>
    public static bool IsActive => Role != LanRole.None && State == LanState.InGame;

    /// <summary>
    ///     Player slot controlled on this machine.
    /// </summary>
    public static int LocalPlayerIndex { get; set; }

    /// <summary>
    ///     Total number of connected players in this session.
    /// </summary>
    public static int PlayerCount { get; set; } = 1;

    /// <summary>
    ///     Stage index to load.
    /// </summary>
    public static int StageIndex { get; set; } = DefaultStageIndex;

    /// <summary>
    ///     Synchronised random seed.
    /// </summary>
    public static int RandomSeed { get; set; } = DefaultRandomSeed;

    /// <summary>
    ///     Synchronised logic tick rate.
    /// </summary>
    public static int HostTickRate { get; set; } = DefaultHostTickRate;

    /// <summary>
    ///     Remote peer endpoint (used by client to address host).
    /// </summary>
    public static IPEndPoint? RemoteEndPoint { get; set; }

    /// <summary>
    ///     Determines if the specified slot index is currently connected.
    /// </summary>
    public static bool IsSlotConnected(int slot) => (uint)slot < MaxPlayers && SlotConnected[slot];

    /// <summary>
    ///     Sets the connection flag for a slot.
    /// </summary>
    public static void SetSlotConnected(int slot, bool connected)
    {
        if ((uint)slot < MaxPlayers)
            SlotConnected[slot] = connected;
    }

    /// <summary>
    ///     Retrieves the character chosen for the specified slot.
    /// </summary>
    public static PlayerCharacter GetSlotCharacter(int slot) =>
        (uint)slot < MaxPlayers ? SlotCharacters[slot] : PlayerCharacter.Sonic;

    /// <summary>
    ///     Sets the character chosen for the specified slot.
    /// </summary>
    public static void SetSlotCharacter(int slot, PlayerCharacter character)
    {
        if ((uint)slot < MaxPlayers)
            SlotCharacters[slot] = character;
    }

    /// <summary>
    ///     Clamps a logical viewport resolution to valid synchronised bounds, falling back to the reference resolution.
    /// </summary>
    public static LanViewSize SanitizeViewSize(int width, int height) =>
        width <= 0 || height <= 0
            ? DefaultViewSize
            : new LanViewSize(
                (ushort)Math.Clamp(width, 1, MaxViewDimension),
                (ushort)Math.Clamp(height, 1, MaxViewDimension));

    /// <summary>
    ///     Clamps a logical viewport resolution vector to valid synchronised bounds.
    /// </summary>
    public static LanViewSize SanitizeViewSize(Vector2I size) => SanitizeViewSize(size.X, size.Y);

    /// <summary>
    ///     Clamps a <see cref="LanViewSize" /> to valid synchronised bounds.
    /// </summary>
    public static LanViewSize SanitizeViewSize(LanViewSize size) => SanitizeViewSize(size.Width, size.Height);

    /// <summary>
    ///     Retrieves the synchronised logical viewport size for the specified slot.
    /// </summary>
    public static LanViewSize GetSlotViewSize(int slot) =>
        (uint)slot < MaxPlayers ? SlotViewSizes[slot] : DefaultViewSize;

    /// <summary>
    ///     Retrieves the synchronised logical viewport size for the specified slot as a <see cref="Vector2I" />.
    /// </summary>
    public static Vector2I GetSlotViewSizeVector(int slot)
    {
        LanViewSize size = GetSlotViewSize(slot);
        return new Vector2I(size.Width, size.Height);
    }

    /// <summary>
    ///     Sets the synchronised logical viewport size for the specified slot.
    /// </summary>
    public static void SetSlotViewSize(int slot, LanViewSize size)
    {
        if ((uint)slot < MaxPlayers)
            SlotViewSizes[slot] = SanitizeViewSize(size);
    }

    /// <summary>
    ///     Sets the synchronised logical viewport size for the specified slot.
    /// </summary>
    public static void SetSlotViewSize(int slot, Vector2I size) => SetSlotViewSize(slot, SanitizeViewSize(size));

    /// <summary>
    ///     Sets the synchronised logical viewport size for the specified slot.
    /// </summary>
    public static void SetSlotViewSize(int slot, int width, int height) =>
        SetSlotViewSize(slot, SanitizeViewSize(width, height));

    /// <summary>
    ///     Retrieves the client endpoint for the specified slot.
    /// </summary>
    public static IPEndPoint? GetClientEndPoint(int slot) =>
        (uint)slot < MaxPlayers ? ClientEndPoints[slot] : null;

    /// <summary>
    ///     Sets the client endpoint for the specified slot.
    /// </summary>
    public static void SetClientEndPoint(int slot, IPEndPoint? endPoint)
    {
        if ((uint)slot < MaxPlayers)
            ClientEndPoints[slot] = endPoint;
    }

    /// <summary>
    ///     Returns a bitmask where each bit indicates if the slot is connected.
    /// </summary>
    public static byte GetSlotMask()
    {
        var mask = 0;
        for (var i = 0; i < MaxPlayers; i++)
            if (SlotConnected[i])
                mask |= 1 << i;

        return (byte)mask;
    }

    /// <summary>
    ///     Applies a bitmask to update the connection state of all slots.
    /// </summary>
    public static void ApplySlotMask(byte mask)
    {
        for (var i = 0; i < MaxPlayers; i++)
            SlotConnected[i] = (mask & (1 << i)) != 0;
    }

    /// <summary>
    ///     Calculates the number of currently connected players.
    /// </summary>
    public static int CountConnectedPlayers()
    {
        var count = 0;
        for (var i = 0; i < MaxPlayers; i++)
            if (SlotConnected[i])
                count++;

        return Math.Max(1, count);
    }

    /// <summary>
    ///     Resets the session back to an idle client lobby state while preserving the network mode and local character.
    /// </summary>
    public static void ResetClientToIdle()
    {
        PlayerCharacter localCharacter = GetSlotCharacter(LocalPlayerIndex);
        LanViewSize localViewSize = GetSlotViewSize(LocalPlayerIndex);
        Reset();
        Role = LanRole.Client;
        State = LanState.Idle;
        LocalPlayerIndex = 1;
        SetSlotConnected(1, true);
        SetSlotCharacter(1, localCharacter);
        SetSlotViewSize(1, localViewSize);
    }

    /// <summary>
    ///     Resets session state to idle.
    /// </summary>
    public static void Reset()
    {
        Role = LanRole.None;
        State = LanState.Idle;
        LocalPlayerIndex = 0;
        PlayerCount = 1;
        RemoteEndPoint = null;
        Array.Clear(SlotConnected);
        Array.Clear(ClientEndPoints);
        Array.Fill(SlotViewSizes, DefaultViewSize);
        SlotCharacters[0] = PlayerCharacter.Sonic;
        SlotCharacters[1] = PlayerCharacter.Tails;
        SlotCharacters[2] = PlayerCharacter.Knuckles;
        SlotCharacters[3] = PlayerCharacter.Amy;
    }

    private static LanViewSize[] CreateDefaultSlotViewSizes()
    {
        var sizes = new LanViewSize[MaxPlayers];
        Array.Fill(sizes, DefaultViewSize);
        return sizes;
    }
}
