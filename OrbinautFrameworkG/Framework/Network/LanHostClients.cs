using System.Net;
using System.Net.Sockets;

namespace Framework.Network;

/// <summary>
///     Manages pending and connected client TCP sockets and stream buffers for the LAN host.
/// </summary>
public static class LanHostClients
{
    private const int PendingMax = LanSession.MaxPlayers;
    private const int DisconnectedResult = -1;

    private static readonly Socket?[] ClientSockets = new Socket?[LanSession.MaxPlayers];
    private static readonly byte[][] ClientStreamBuffers = LanStreamFraming.CreateStreamBuffers(LanSession.MaxPlayers);
    private static readonly int[] ClientStreamLengths = new int[LanSession.MaxPlayers];

    private static readonly Socket?[] PendingSockets = new Socket?[PendingMax];
    private static readonly byte[][] PendingStreamBuffers = LanStreamFraming.CreateStreamBuffers(PendingMax);
    private static readonly int[] PendingStreamLengths = new int[PendingMax];

    public static void PromotePendingToSlot(int slot, EndPoint endPoint)
    {
        for (var i = 0; i < PendingMax; i++)
        {
            Socket? pending = PendingSockets[i];
            if (pending is null || !LanTransport.EndPointsEqual(pending.RemoteEndPoint, endPoint))
                continue;

            LanStreamFraming.CloseSocket(ref ClientSockets[slot]);
            ClientSockets[slot] = pending;

            int length = PendingStreamLengths[i];
            if (length > 0)
                Array.Copy(PendingStreamBuffers[i], ClientStreamBuffers[slot], length);
            ClientStreamLengths[slot] = length;

            PendingSockets[i] = null;
            PendingStreamLengths[i] = 0;
            return;
        }
    }

    public static void DisconnectSlot(int slot)
    {
        LanStreamFraming.CloseSocket(ref ClientSockets[slot]);
        ClientStreamLengths[slot] = 0;
    }

    public static void CloseAll()
    {
        for (var i = 0; i < LanSession.MaxPlayers; i++)
            DisconnectSlot(i);

        for (var i = 0; i < PendingMax; i++)
        {
            LanStreamFraming.CloseSocket(ref PendingSockets[i]);
            PendingStreamLengths[i] = 0;
        }
    }

    public static Socket? FindTcpTarget(EndPoint endPoint)
    {
        for (var i = 1; i < LanSession.MaxPlayers; i++)
        {
            Socket? clientSocket = ClientSockets[i];
            if (clientSocket is { Connected: true } &&
                LanTransport.EndPointsEqual(clientSocket.RemoteEndPoint, endPoint))
                return clientSocket;
        }

        return null;
    }

    public static int ReceiveFromHostSockets(
        Socket? tcpListener,
        Span<byte> buffer,
        ref EndPoint remoteEndPoint)
    {
        AcceptPendingClients(tcpListener);

        int pendingBytes = ReceiveFromPendingClients(buffer, ref remoteEndPoint);
        if (pendingBytes > 0) return pendingBytes;

        return ReceiveFromConnectedClients(buffer, ref remoteEndPoint);
    }

    public static void CollectSockets(List<Socket> readSockets)
    {
        for (var i = 0; i < PendingMax; i++)
        {
            Socket? pending = PendingSockets[i];
            if (pending is not null)
                readSockets.Add(pending);
        }

        for (var i = 1; i < LanSession.MaxPlayers; i++)
        {
            Socket? client = ClientSockets[i];
            if (client is not null)
                readSockets.Add(client);
        }
    }

    private static int ReceiveFromPendingClients(Span<byte> buffer, ref EndPoint remoteEndPoint)
    {
        for (var i = 0; i < PendingMax; i++)
        {
            Socket? pendingSocket = PendingSockets[i];
            if (pendingSocket is null) continue;

            int result = LanStreamFraming.TryReceiveStreamPacket(
                pendingSocket,
                PendingStreamBuffers[i],
                ref PendingStreamLengths[i],
                buffer,
                ref remoteEndPoint);

            switch (result)
            {
                case DisconnectedResult:
                    LanStreamFraming.CloseSocket(ref PendingSockets[i]);
                    PendingStreamLengths[i] = 0;
                    continue;
                case > 0:
                    return result;
            }
        }

        return 0;
    }

    private static int ReceiveFromConnectedClients(Span<byte> buffer, ref EndPoint remoteEndPoint)
    {
        for (var i = 1; i < LanSession.MaxPlayers; i++)
        {
            Socket? clientSocket = ClientSockets[i];
            if (clientSocket is null) continue;

            int result = LanStreamFraming.TryReceiveStreamPacket(
                clientSocket,
                ClientStreamBuffers[i],
                ref ClientStreamLengths[i],
                buffer,
                ref remoteEndPoint);

            switch (result)
            {
                case DisconnectedResult:
                {
                    EndPoint? endPoint = LanSession.GetClientEndPoint(i) ?? clientSocket.RemoteEndPoint;
                    if (endPoint is not null)
                        remoteEndPoint = endPoint;
                    DisconnectSlot(i);
                    return LanPackets.WriteDisconnect(buffer);
                }
                case > 0:
                    return result;
            }
        }

        return 0;
    }

    private static void AcceptPendingClients(Socket? tcpListener)
    {
        if (tcpListener is null) return;
        while (true)
            try
            {
                if (!tcpListener.Poll(0, SelectMode.SelectRead)) break;

                Socket client = tcpListener.Accept();
                client.NoDelay = true;
                client.Blocking = false;
                if (AddPendingClient(client)) continue;
                client.Close();
                client.Dispose();
            }
            catch (SocketException exception) when
                (exception.SocketErrorCode is SocketError.WouldBlock or SocketError.IOPending)
            {
                break;
            }
            catch (Exception exception)
            {
                _ = exception;
                break;
            }
    }

    private static bool AddPendingClient(Socket client)
    {
        for (var i = 0; i < PendingMax; i++)
        {
            if (PendingSockets[i] is not null) continue;
            PendingSockets[i] = client;
            PendingStreamLengths[i] = 0;
            return true;
        }

        return false;
    }
}
