using System.Net;
using System.Net.Sockets;

namespace Framework.Network;

/// <summary>
///     Provides hybrid TCP and UDP socket transport for LAN discovery and deterministic lockstep communication.
/// </summary>
public static class LanTransport
{
    private static readonly Lock SocketLock = new();

    private static Socket? _discoverySocket;
    private static Socket? _beaconListenerSocket;
    private static Socket? _tcpListener;
    private static IPEndPoint[] _discoveryBroadcastEndPoints = [new(IPAddress.Broadcast, LanSession.DefaultPort)];
    private static IPEndPoint[] _beaconBroadcastEndPoints = [new(IPAddress.Broadcast, LanSession.DiscoveryBeaconPort)];
    private static int _broadcastResolveGeneration;

    /// <summary>
    ///     Whether any network socket is open and initialised.
    /// </summary>
    public static bool IsOpen
    {
        get
        {
            if (LanSession.Mode == NetworkMode.Steam) return SteamTransport.IsOpen;

            lock (SocketLock)
            {
                return _discoverySocket is not null ||
                       _beaconListenerSocket is not null ||
                       _tcpListener is not null ||
                       LanTcpClient.IsOpenLocked;
            }
        }
    }

    /// <summary>
    ///     Whether background I/O socket pumping is active.
    /// </summary>
    public static bool IsBackgroundIoActive => LanReceiveQueue.IsBackgroundIoActive;

    /// <summary>
    ///     Pumps underlying network transport events if necessary.
    /// </summary>
    public static void Poll()
    {
        if (LanSession.Mode == NetworkMode.Steam)
            SteamTransport.Poll();
    }

    /// <summary>
    ///     Initialises host sockets bound to the designated port: UDP for discovery, TCP listener for clients.
    /// </summary>
    /// <param name="port">The local port to bind.</param>
    public static void InitializeHost(int port = LanSession.DefaultPort)
    {
        Close();

        if (LanSession.Mode == NetworkMode.Steam)
        {
            SteamTransport.InitializeHost();
            return;
        }

        AndroidMulticastLock.Acquire();
        Socket udp = LanStreamFraming.CreateUdpSocket();
        udp.Bind(new IPEndPoint(IPAddress.Any, port));
        Socket tcp = LanStreamFraming.CreateTcpListener(port);

        int generation;
        lock (SocketLock)
        {
            _discoverySocket = udp;
            _tcpListener = tcp;
            _discoveryBroadcastEndPoints = [new IPEndPoint(IPAddress.Broadcast, port)];
            _beaconBroadcastEndPoints = [new IPEndPoint(IPAddress.Broadcast, LanSession.DiscoveryBeaconPort)];
            generation = ++_broadcastResolveGeneration;
        }

        ResolveBroadcastTargetsAsync(port, true, generation);
    }

    /// <summary>
    ///     Initialises a client UDP socket bound to an ephemeral port for discovering local hosts.
    /// </summary>
    public static void InitializeClient()
    {
        Close();

        if (LanSession.Mode == NetworkMode.Steam)
        {
            SteamTransport.InitializeClient();
            return;
        }

        AndroidMulticastLock.Acquire();
        Socket udp = LanStreamFraming.CreateUdpSocket();
        udp.Bind(new IPEndPoint(IPAddress.Any, 0));
        Socket? beaconListener = TryCreateBeaconListenerSocket(LanSession.DiscoveryBeaconPort);

        int generation;
        lock (SocketLock)
        {
            _discoverySocket = udp;
            _beaconListenerSocket = beaconListener;
            _discoveryBroadcastEndPoints = [new IPEndPoint(IPAddress.Broadcast, LanSession.DefaultPort)];
            generation = ++_broadcastResolveGeneration;
        }

        ResolveBroadcastTargetsAsync(LanSession.DefaultPort, false, generation);
    }

    /// <summary>
    ///     Connects the client TCP stream socket to the specified host endpoint.
    /// </summary>
    /// <param name="hostEndPoint">The target host endpoint.</param>
    /// <returns><c>true</c> if successfully connected; otherwise, <c>false</c>.</returns>
    public static bool ConnectHost(IPEndPoint hostEndPoint)
    {
        lock (SocketLock)
        {
            if (LanTcpClient.IsConnectedToLocked(hostEndPoint))
                return true;

            LanTcpClient.CloseLocked();
        }

        Socket? socket = LanTcpClient.TryDial(hostEndPoint);
        if (socket is null) return false;

        lock (SocketLock)
        {
            LanTcpClient.AttachConnectedLocked(socket);
        }

        return true;
    }

    /// <summary>
    ///     Transfers an accepted pending client socket into the designated player slot.
    /// </summary>
    /// <param name="slot">The target slot index.</param>
    /// <param name="endPoint">The remote endpoint of the pending connection.</param>
    public static void PromotePendingToSlot(int slot, EndPoint endPoint)
    {
        if (LanSession.Mode == NetworkMode.Steam)
        {
            SteamTransport.PromoteSlot(slot, endPoint);
            return;
        }

        if ((uint)slot >= LanSession.MaxPlayers) return;

        lock (SocketLock)
        {
            LanHostClients.PromotePendingToSlot(slot, endPoint);
        }
    }

    /// <summary>
    ///     Closes and disconnects the client socket in the designated slot.
    /// </summary>
    /// <param name="slot">The player slot to disconnect.</param>
    public static void DisconnectSlot(int slot)
    {
        if (LanSession.Mode == NetworkMode.Steam)
        {
            SteamTransport.DisconnectSlot(slot);
            return;
        }

        if ((uint)slot >= LanSession.MaxPlayers) return;

        lock (SocketLock)
        {
            LanHostClients.DisconnectSlot(slot);
        }
    }

    /// <summary>
    ///     Closes and disposes all sockets and resets stream buffers.
    /// </summary>
    public static void Close()
    {
        StopBackgroundIo();
        SteamTransport.Close();

        lock (SocketLock)
        {
            _broadcastResolveGeneration++;
            LanStreamFraming.CloseSocket(ref _discoverySocket);
            LanStreamFraming.CloseSocket(ref _beaconListenerSocket);
            LanStreamFraming.CloseSocket(ref _tcpListener);
            LanTcpClient.CloseLocked();
            LanHostClients.CloseAll();
        }

        AndroidMulticastLock.Release();
        LanSendQueue.Clear();
        LanReceiveQueue.Clear();
    }

    /// <summary>
    ///     Sends packet bytes to the specified endpoint, preferring TCP if connected.
    /// </summary>
    /// <param name="data">The byte buffer to send.</param>
    /// <param name="endPoint">The target endpoint.</param>
    public static void SendTo(ReadOnlySpan<byte> data, EndPoint endPoint)
    {
        if (data.IsEmpty) return;

        if (LanSession.Mode == NetworkMode.Steam)
        {
            SteamTransport.SendTo(data, endPoint);
            return;
        }

        if (LanSendQueue.TryEnqueue(data, endPoint)) return;

        SendToImmediate(data, endPoint);
    }

    /// <summary>
    ///     Sends packet bytes to all connected client slots, optionally excluding a slot or endpoint.
    /// </summary>
    public static void SendToConnectedClients(
        ReadOnlySpan<byte> data,
        int excludeSlot = -1,
        EndPoint? excludeEndPoint = null)
    {
        for (var i = 1; i < LanSession.MaxPlayers; i++)
        {
            if (i == excludeSlot || !LanSession.IsSlotConnected(i)) continue;
            IPEndPoint? endPoint = LanSession.GetClientEndPoint(i);
            if (endPoint is null) continue;
            if (excludeEndPoint is not null && EndPointsEqual(endPoint, excludeEndPoint)) continue;
            SendTo(data, endPoint);
        }
    }

    /// <summary>
    ///     Broadcasts packet bytes across the local network subnets via UDP, or to all SDR clients in Steam mode.
    /// </summary>
    /// <param name="data">The byte buffer to broadcast.</param>
    public static void Broadcast(ReadOnlySpan<byte> data) => BroadcastToTargets(data, false);

    /// <summary>
    ///     Broadcasts host discovery beacon bytes across the local network subnets on the client beacon port.
    /// </summary>
    /// <param name="data">The beacon packet bytes to broadcast.</param>
    public static void BroadcastBeacon(ReadOnlySpan<byte> data) => BroadcastToTargets(data, true);

    /// <summary>
    ///     Starts the dedicated background network I/O worker threads.
    /// </summary>
    public static void StartBackgroundIo()
    {
        LanReceiveQueue.StartBackgroundIo();
        LanSendQueue.Start();
    }

    /// <summary>
    ///     Stops the background network I/O worker threads.
    /// </summary>
    public static void StopBackgroundIo()
    {
        LanSendQueue.StopAndDrain();
        LanReceiveQueue.StopBackgroundIo();
    }

    /// <summary>
    ///     Receives available framed packets or UDP datagrams without blocking.
    /// </summary>
    /// <param name="buffer">The destination buffer.</param>
    /// <param name="remoteEndPoint">The sender endpoint.</param>
    /// <returns>The number of bytes read, or 0 if no packet is available.</returns>
    public static int Receive(Span<byte> buffer, ref EndPoint remoteEndPoint)
    {
        if (LanSession.Mode == NetworkMode.Steam) return SteamTransport.Receive(buffer, ref remoteEndPoint);

        int dequeued = LanReceiveQueue.Dequeue(buffer, ref remoteEndPoint);
        if (dequeued > 0) return dequeued;

        return IsBackgroundIoActive ? 0 : ReceiveFromSockets(buffer, ref remoteEndPoint);
    }

    /// <summary>
    ///     Compares two endpoints for equality based on IP address and port.
    /// </summary>
    /// <param name="a">The first endpoint.</param>
    /// <param name="b">The second endpoint.</param>
    /// <returns><c>true</c> if both endpoints represent the same address and port; otherwise, <c>false</c>.</returns>
    public static bool EndPointsEqual(EndPoint? a, EndPoint? b)
    {
        if (ReferenceEquals(a, b)) return true;
        if (a is not IPEndPoint endPointA || b is not IPEndPoint endPointB) return false;
        if (endPointA.Port != endPointB.Port) return false;
        if (endPointA.Address.Equals(endPointB.Address)) return true;
        return IPAddress.IsLoopback(endPointA.Address) && IPAddress.IsLoopback(endPointB.Address);
    }

    public static int ReceiveFromSockets(Span<byte> buffer, ref EndPoint remoteEndPoint)
    {
        lock (SocketLock)
        {
            int streamBytes = LanSession.Role switch
            {
                LanRole.Client => LanTcpClient.ReceiveLocked(buffer, ref remoteEndPoint),
                LanRole.Host => LanHostClients.ReceiveFromHostSockets(_tcpListener, buffer, ref remoteEndPoint),
                _ => 0
            };

            if (streamBytes > 0) return streamBytes;

            int discoveryBytes = ReceiveFromUdpSocketLocked(_discoverySocket, buffer, ref remoteEndPoint);
            return discoveryBytes > 0
                ? discoveryBytes
                : ReceiveFromUdpSocketLocked(_beaconListenerSocket, buffer, ref remoteEndPoint);
        }
    }

    public static void CollectActiveSockets(List<Socket> readSockets)
    {
        readSockets.Clear();
        lock (SocketLock)
        {
            if (_discoverySocket is not null) readSockets.Add(_discoverySocket);
            if (_beaconListenerSocket is not null) readSockets.Add(_beaconListenerSocket);
            if (_tcpListener is not null) readSockets.Add(_tcpListener);
            LanTcpClient.CollectSocketLocked(readSockets);
            if (LanSession.Role == LanRole.Host)
                LanHostClients.CollectSockets(readSockets);
        }
    }

    public static void SendToImmediate(ReadOnlySpan<byte> data, EndPoint endPoint)
    {
        if (data.IsEmpty) return;

        Socket? tcpTarget;
        Socket? discovery = null;

        lock (SocketLock)
        {
            tcpTarget = FindTcpTargetLocked(endPoint);
            if (tcpTarget is null)
                discovery = _discoverySocket;
        }

        if (tcpTarget is not null)
        {
            LanStreamFraming.SendAllTcp(tcpTarget, data);
            return;
        }

        if (discovery is null) return;

        try
        {
            discovery.SendTo(data, endPoint);
        }
        catch (Exception exception)
        {
            _ = exception;
        }
    }

    private static void BroadcastToTargets(ReadOnlySpan<byte> data, bool isBeacon)
    {
        if (LanSession.Mode == NetworkMode.Steam)
        {
            SteamTransport.Broadcast(data);
            return;
        }

        if (data.IsEmpty) return;

        Socket? discovery;
        IPEndPoint[] targets;
        lock (SocketLock)
        {
            discovery = _discoverySocket;
            targets = isBeacon ? _beaconBroadcastEndPoints : _discoveryBroadcastEndPoints;
        }

        if (discovery is null) return;

        foreach (IPEndPoint target in targets)
            try
            {
                discovery.SendTo(data, target);
            }
            catch (Exception exception)
            {
                _ = exception;
            }
    }

    private static Socket? FindTcpTargetLocked(EndPoint endPoint) => LanSession.Role switch
    {
        LanRole.Client => LanTcpClient.ConnectedSocketLocked,
        LanRole.Host => LanHostClients.FindTcpTarget(endPoint),
        _ => null
    };

    private static Socket? TryCreateBeaconListenerSocket(int port)
    {
        Socket? socket = null;
        try
        {
            socket = LanStreamFraming.CreateUdpSocket();
            socket.Bind(new IPEndPoint(IPAddress.Any, port));
            return socket;
        }
        catch (Exception exception)
        {
            _ = exception;
            LanStreamFraming.CloseSocket(ref socket);
            return null;
        }
    }

    private static int ReceiveFromUdpSocketLocked(Socket? socket, Span<byte> buffer, ref EndPoint remoteEndPoint)
    {
        if (socket is null || socket.Available <= 0) return 0;

        try
        {
            int bytes = socket.ReceiveFrom(buffer, ref remoteEndPoint);
            if (bytes > 0) return bytes;
        }
        catch (SocketException exception) when
            (exception.SocketErrorCode is SocketError.WouldBlock or SocketError.ConnectionReset
                 or SocketError.IOPending)
        {
        }
        catch (Exception exception)
        {
            _ = exception;
        }

        return 0;
    }

    private static void ResolveBroadcastTargetsAsync(int discoveryPort, bool resolveBeacon, int generation) =>
        ThreadPool.QueueUserWorkItem(static state =>
        {
            (int port, bool includeBeacon, int targetGeneration) = state;
            IPEndPoint[] discoveryTargets = LanBroadcastTargets.Resolve(port);
            IPEndPoint[]? beaconTargets =
                includeBeacon ? LanBroadcastTargets.Resolve(LanSession.DiscoveryBeaconPort) : null;

            lock (SocketLock)
            {
                if (_broadcastResolveGeneration != targetGeneration) return;
                _discoveryBroadcastEndPoints = discoveryTargets;
                if (beaconTargets is not null)
                    _beaconBroadcastEndPoints = beaconTargets;
            }
        }, (discoveryPort, resolveBeacon, generation), false);
}
