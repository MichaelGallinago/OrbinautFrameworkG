#if ENABLE_STEAMWORKS
using System.Net;
using Framework.Utilities;
using Steamworks;
using Steamworks.Data;
using Environment = System.Environment;

namespace Framework.Network;

/// <summary>
///     Provides Steam Datagram Relay (SDR) P2P transport using Facepunch.Steamworks.
/// </summary>
public static class SteamTransport
{
    private const uint AppId = 480;
    private const string SteamAppIdEnvironmentVariable = "SteamAppId";
    private const string SteamGameIdEnvironmentVariable = "SteamGameId";
    public const SendType DefaultSendType = SendType.Reliable | SendType.NoDelay;

    private static readonly string AppIdString = $"{AppId}";
    private static readonly Lock ConnectionLock = new();

    private static SteamHostSocketManager? _socketManager;
    private static SteamClientConnectionManager? _connectionManager;
    private static bool _initialized;
    private static bool _initAttempted;

    /// <summary>
    ///     Virtual endpoint representing the host slot in Steam mode.
    /// </summary>
    public static IPEndPoint HostEndPoint => SteamPacketQueue.SlotEndPoints[0];

    /// <summary>
    ///     Whether the Steam API is initialised and active.
    /// </summary>
    public static bool IsAvailable => SteamClient.IsValid;

    /// <summary>
    ///     Whether an active Steam lobby is currently created.
    /// </summary>
    public static bool HasActiveLobby => SteamLobbyManager.HasActiveLobby;

    /// <summary>
    ///     Whether a socket or connection manager is currently active.
    /// </summary>
    public static bool IsOpen
    {
        get
        {
            lock (ConnectionLock)
            {
                return _socketManager is not null || _connectionManager is not null;
            }
        }
    }

    public static bool HasHostSocket
    {
        get
        {
            lock (ConnectionLock)
            {
                return _socketManager is not null;
            }
        }
    }

    /// <summary>
    ///     Whether the native Steam overlay is currently active.
    /// </summary>
    public static bool IsOverlayActive => SteamLobbyManager.IsOverlayActive;

    /// <summary>
    ///     Local Steam ID64, or 0 if Steam is not available.
    /// </summary>
    public static ulong LocalSteamId => SteamClient.IsValid ? SteamClient.SteamId.Value : 0;

    /// <summary>
    ///     Local Steam persona name, or empty string if not available.
    /// </summary>
    public static string LocalPersonaName => SteamClient.IsValid ? SteamClient.Name : string.Empty;

    /// <summary>
    ///     Initialises Steamworks with the designated App ID if not already initialised.
    /// </summary>
    public static bool EnsureInitialized(bool forceRetry = false)
    {
        if (!PlatformInfo.SupportsSteamCoOp) return false;
        if (SteamClient.IsValid) return true;
        if (!forceRetry && _initAttempted && !_initialized) return false;

        _initAttempted = true;
        try
        {
            Environment.SetEnvironmentVariable(SteamAppIdEnvironmentVariable, AppIdString);
            Environment.SetEnvironmentVariable(SteamGameIdEnvironmentVariable, AppIdString);
            SteamNativeLoader.EnsureReady();
            SteamClient.Init(AppId, false);
            if (SteamClient.IsValid)
            {
                SteamNetworkingUtils.InitRelayNetworkAccess();
                _initialized = true;
                SteamLobbyManager.HookEvents();
                return true;
            }
        }
        catch (Exception exception)
        {
            _ = exception;
        }

        _initialized = false;
        return false;
    }

    /// <summary>
    ///     Joins the designated Steam lobby by its 64-bit ID and connects to the lobby host.
    /// </summary>
    public static void JoinLobby(ulong lobbyId) => SteamLobbyManager.JoinLobby(lobbyId);

    /// <summary>
    ///     Initialises a Steam Datagram Relay listening socket for host role.
    /// </summary>
    public static void InitializeHost()
    {
        Close();
        if (!EnsureInitialized()) return;

        SteamPacketQueue.Clear();
        SteamHostConnections.Clear();

        try
        {
            SteamHostSocketManager? manager = SteamNetworkingSockets.CreateRelaySocket<SteamHostSocketManager>();
            lock (ConnectionLock)
            {
                _socketManager = manager;
            }

            SteamLobbyManager.CreateLobby();
        }
        catch (Exception exception)
        {
            _ = exception;
        }
    }

    /// <summary>
    ///     Initialises client state for Steam transport.
    /// </summary>
    public static void InitializeClient()
    {
        Close();
        EnsureInitialized();
        SteamPacketQueue.Clear();
    }

    /// <summary>
    ///     Opens the native Steam game invite overlay if active.
    /// </summary>
    public static void OpenInviteOverlay() => SteamLobbyManager.OpenInviteOverlay();

    /// <summary>
    ///     Cancels any pending request to open the Steam invite overlay when the lobby finishes creation.
    /// </summary>
    public static void CancelPendingInviteOverlay() => SteamLobbyManager.CancelPendingInviteOverlay();

    /// <summary>
    ///     Opens the native Steam friends overlay to view friends and join active games.
    /// </summary>
    public static void OpenFriendsOverlay() => SteamLobbyManager.OpenFriendsOverlay();

    /// <summary>
    ///     Sends packet bytes to the specified endpoint over Steam SDR.
    /// </summary>
    public static void SendTo(ReadOnlySpan<byte> data, EndPoint endPoint)
    {
        if (data.IsEmpty) return;

        if (LanSession.Role == LanRole.Client)
        {
            Connection connection;
            lock (ConnectionLock)
            {
                if (_connectionManager is null) return;
                connection = _connectionManager.Connection;
            }

            SteamHostConnections.SendRaw(connection, data);
            return;
        }

        if (LanSession.Role == LanRole.Host)
            SteamHostConnections.SendToEndPoint(data, endPoint);
    }

    /// <summary>
    ///     Broadcasts packet bytes to all connected clients over Steam SDR.
    /// </summary>
    public static void Broadcast(ReadOnlySpan<byte> data)
    {
        if (data.IsEmpty || LanSession.Role != LanRole.Host) return;
        SteamHostConnections.Broadcast(data);
    }

    /// <summary>
    ///     Pumps incoming network packets on active SDR host sockets and client connection managers.
    /// </summary>
    public static void PollSockets()
    {
        if (!SteamClient.IsValid) return;

        SteamHostSocketManager? socketManager;
        SteamClientConnectionManager? connectionManager;
        lock (ConnectionLock)
        {
            socketManager = _socketManager;
            connectionManager = _connectionManager;
        }

        socketManager?.Receive();
        connectionManager?.Receive();
    }

    /// <summary>
    ///     Runs pending Steam callbacks and pumps transport messages.
    /// </summary>
    public static void Poll()
    {
        SteamLobbyManager.PollCallbacks();
        if (!LanTransport.IsBackgroundIoActive)
            PollSockets();
    }

    /// <summary>
    ///     Receives available queued packets from Steam without blocking.
    /// </summary>
    public static int Receive(Span<byte> buffer, ref EndPoint remoteEndPoint)
    {
        if (!LanTransport.IsBackgroundIoActive)
            PollSockets();

        return SteamPacketQueue.Dequeue(buffer, ref remoteEndPoint);
    }

    /// <summary>
    ///     Closes and disconnects the client connection in the designated slot.
    /// </summary>
    public static void DisconnectSlot(int slot) => SteamHostConnections.DisconnectSlot(slot);

    /// <summary>
    ///     Promotes an established connection into the specified slot.
    /// </summary>
    public static void PromoteSlot(int slot, EndPoint endPoint) => SteamHostConnections.PromoteSlot(slot, endPoint);

    /// <summary>
    ///     Closes all active Steam sockets, connections, and lobbies.
    /// </summary>
    public static void Close()
    {
        LanTransport.StopBackgroundIo();
        SteamLobbyManager.ResetAndLeave();
        CloseConnections();
    }

    /// <summary>
    ///     Closes active Steam sessions, unhooks static Steamworks events, and shuts down the Steam client.
    /// </summary>
    public static void Shutdown()
    {
        Close();
        SteamLobbyManager.UnhookEvents();
        if (SteamClient.IsValid)
            SteamClient.Shutdown();
        _initialized = false;
        _initAttempted = false;
    }

    public static void ConnectHost(ulong hostSteamId, bool preserveLobby = false)
    {
        if (preserveLobby)
            CloseConnections();
        else
            Close();

        if (!EnsureInitialized() || hostSteamId == 0) return;

        SteamPacketQueue.Clear();
        try
        {
            SteamClientConnectionManager? manager =
                SteamNetworkingSockets.ConnectRelay<SteamClientConnectionManager>(hostSteamId);
            lock (ConnectionLock)
            {
                _connectionManager = manager;
            }
        }
        catch (Exception exception)
        {
            _ = exception;
        }
    }

    public static int AssignOrFindSlot(Connection connection) => SteamHostConnections.AssignOrFindSlot(connection);

    public static int ReleaseSlotForDisconnected(Connection connection) =>
        SteamHostConnections.ReleaseSlotForDisconnected(connection);

    public static int GetOrAssignSlotForMessage(Connection connection, out bool assignedNewSlot) =>
        SteamHostConnections.GetOrAssignSlotForMessage(connection, out assignedNewSlot);

    private static void CloseConnections()
    {
        SteamClientConnectionManager? connectionManager;
        SteamHostSocketManager? socketManager;

        lock (ConnectionLock)
        {
            connectionManager = _connectionManager;
            _connectionManager = null;
            socketManager = _socketManager;
            _socketManager = null;
        }

        SteamHostConnections.CloseAll();

        if (connectionManager is not null)
            try
            {
                connectionManager.Close();
            }
            catch (Exception exception)
            {
                _ = exception;
            }

        if (socketManager is not null)
            try
            {
                socketManager.Close();
            }
            catch (Exception exception)
            {
                _ = exception;
            }

        SteamPacketQueue.Clear();
    }

    /// <summary>
    ///     Occurs when an incoming game invite via Steam Lobby is accepted by the local user.
    /// </summary>
    public static event Action? OnLobbyInviteAccepted
    {
        add => SteamLobbyManager.OnLobbyInviteAccepted += value;
        remove => SteamLobbyManager.OnLobbyInviteAccepted -= value;
    }
}
#endif
