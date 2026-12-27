using System.Net;
using System.Net.Sockets;

namespace Framework.Network;

/// <summary>
///     Manages the client-side TCP stream socket and receive buffer for LAN sessions.
/// </summary>
public static class LanTcpClient
{
    private const int ConnectPollTimeoutMicroseconds = 50_000;
    private const int DisconnectedResult = -1;

    private static readonly byte[] ReceiveStream = new byte[LanStreamFraming.StreamBufferSize];

    private static Socket? _socket;
    private static int _receiveStreamLength;

    public static bool IsOpenLocked => _socket is not null;

    public static Socket? ConnectedSocketLocked => _socket is { Connected: true } ? _socket : null;

    public static bool IsConnectedToLocked(IPEndPoint hostEndPoint) =>
        _socket is { Connected: true } && LanTransport.EndPointsEqual(_socket.RemoteEndPoint, hostEndPoint);

    public static void AttachConnectedLocked(Socket socket)
    {
        CloseLocked();
        _socket = socket;
        _receiveStreamLength = 0;
    }

    public static void CloseLocked()
    {
        LanStreamFraming.CloseSocket(ref _socket);
        _receiveStreamLength = 0;
    }

    public static void CollectSocketLocked(List<Socket> readSockets)
    {
        if (_socket is not null)
            readSockets.Add(_socket);
    }

    public static int ReceiveLocked(Span<byte> buffer, ref EndPoint remoteEndPoint)
    {
        if (_socket is null) return 0;

        int result = LanStreamFraming.TryReceiveStreamPacket(
            _socket,
            ReceiveStream,
            ref _receiveStreamLength,
            buffer,
            ref remoteEndPoint);

        if (result != DisconnectedResult) return result;

        CloseLocked();
        return LanPackets.WriteDisconnect(buffer);
    }

    public static Socket? TryDial(IPEndPoint hostEndPoint)
    {
        Socket socket = LanStreamFraming.CreateTcpStreamSocket();
        try
        {
            socket.Connect(hostEndPoint);
        }
        catch (SocketException exception) when
            (exception.SocketErrorCode is SocketError.WouldBlock or SocketError.InProgress)
        {
        }
        catch (Exception exception)
        {
            _ = exception;
            socket.Dispose();
            return null;
        }

        if (!socket.Connected)
            try
            {
                if (!socket.Poll(ConnectPollTimeoutMicroseconds, SelectMode.SelectWrite))
                {
                    socket.Dispose();
                    return null;
                }
            }
            catch (Exception exception)
            {
                _ = exception;
                socket.Dispose();
                return null;
            }

        int socketError;
        try
        {
            socketError = (int)(socket.GetSocketOption(SocketOptionLevel.Socket, SocketOptionName.Error) ?? 0);
        }
        catch (Exception exception)
        {
            _ = exception;
            socket.Dispose();
            return null;
        }

        if (socket.Connected && socketError == 0)
            return socket;

        socket.Dispose();
        return null;
    }
}
