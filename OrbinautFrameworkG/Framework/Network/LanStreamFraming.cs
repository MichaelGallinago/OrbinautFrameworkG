using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;

namespace Framework.Network;

/// <summary>
///     Provides socket creation, TCP stream framing, and packet resynchronization helpers for LAN transport.
/// </summary>
public static class LanStreamFraming
{
    public const int StreamBufferSize = 1024;
    private const int SioUdpConnReset = -1744830452;
    private const int MagicSize = 4;
    private const int PollTimeoutMicroseconds = 5_000;
    private const int DisconnectedResult = -1;

    private static readonly byte[] UdpConnResetOff = [0, 0, 0, 0];

    public static byte[][] CreateStreamBuffers(int count)
    {
        var buffers = new byte[count][];
        for (var i = 0; i < count; i++)
            buffers[i] = new byte[StreamBufferSize];
        return buffers;
    }

    public static Socket CreateUdpSocket()
    {
        var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp)
        {
            Blocking = false,
            EnableBroadcast = true
        };
        socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);

        if (!OperatingSystem.IsWindows()) return socket;
        try
        {
            socket.IOControl(SioUdpConnReset, UdpConnResetOff, null);
        }
        catch (Exception exception)
        {
            _ = exception;
        }

        return socket;
    }

    public static Socket CreateTcpListener(int port)
    {
        var listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp)
        {
            Blocking = false
        };
        listener.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
        listener.Bind(new IPEndPoint(IPAddress.Any, port));
        listener.Listen(LanSession.MaxPlayers);
        return listener;
    }

    public static Socket CreateTcpStreamSocket()
    {
        var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp)
        {
            NoDelay = true,
            Blocking = false
        };
        socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
        return socket;
    }

    public static void CloseSocket(ref Socket? socket)
    {
        try
        {
            socket?.Close();
            socket?.Dispose();
        }
        catch (Exception exception)
        {
            _ = exception;
        }
        finally
        {
            socket = null;
        }
    }

    public static void SendAllTcp(Socket socket, ReadOnlySpan<byte> data)
    {
        const int maxWouldBlockRetries = 20;
        var retries = 0;

        while (!data.IsEmpty)
        {
            int sent;
            SocketError error;
            try
            {
                sent = socket.Send(data, SocketFlags.None, out error);
            }
            catch (Exception exception)
            {
                _ = exception;
                break;
            }

            if (error == SocketError.Success && sent > 0)
            {
                data = data[sent..];
                retries = 0;
            }
            else if (error is SocketError.WouldBlock or SocketError.IOPending)
            {
                if (++retries > maxWouldBlockRetries) break;

                try
                {
                    socket.Poll(PollTimeoutMicroseconds, SelectMode.SelectWrite);
                }
                catch (Exception exception)
                {
                    _ = exception;
                    break;
                }
            }
            else
            {
                break;
            }
        }
    }

    public static int TryReceiveStreamPacket(
        Socket socket,
        byte[] streamBuffer,
        ref int streamLength,
        Span<byte> destination,
        ref EndPoint remoteEndPoint)
    {
        if (TryExtractPacket(streamBuffer, ref streamLength, destination, out int packetLength))
        {
            if (socket.RemoteEndPoint is not null)
                remoteEndPoint = socket.RemoteEndPoint;
            return packetLength;
        }

        int read = ReadFromSocket(socket, streamBuffer, ref streamLength);
        switch (read)
        {
            case DisconnectedResult: return DisconnectedResult;
            case > 0 when TryExtractPacket(streamBuffer, ref streamLength, destination, out packetLength):
            {
                if (socket.RemoteEndPoint is not null)
                    remoteEndPoint = socket.RemoteEndPoint;
                return packetLength;
            }
            default: return 0;
        }
    }

    private static int ReadFromSocket(Socket socket, byte[] buffer, ref int length)
    {
        if (length >= buffer.Length) return 0;

        try
        {
            int bytesRead = socket.Receive(
                buffer.AsSpan(length, buffer.Length - length),
                SocketFlags.None,
                out SocketError error);

            switch (error)
            {
                case SocketError.Success when bytesRead == 0: return DisconnectedResult;
                case SocketError.Success:
                    length += bytesRead;
                    return bytesRead;
                case SocketError.WouldBlock or SocketError.IOPending: return 0;
                case SocketError.ConnectionReset or SocketError.ConnectionAborted or SocketError.Shutdown:
                    return DisconnectedResult;
                default: return 0;
            }
        }
        catch (Exception exception)
        {
            _ = exception;
            return DisconnectedResult;
        }
    }

    private static bool TryExtractPacket(
        byte[] streamBuffer,
        ref int streamLength,
        Span<byte> packetDestination,
        out int packetLength)
    {
        packetLength = 0;
        while (streamLength >= LanPackets.HeaderSize)
        {
            uint magic = BinaryPrimitives.ReadUInt32LittleEndian(streamBuffer.AsSpan(0, MagicSize));
            if (magic != LanPackets.Magic)
            {
                if (!TryResyncStream(streamBuffer, ref streamLength)) return false;
                continue;
            }

            var type = (LanPacketType)streamBuffer[MagicSize];
            int requiredSize = LanPackets.GetPacketSize(type);
            if (requiredSize <= 0 || requiredSize > packetDestination.Length)
            {
                streamBuffer.AsSpan(MagicSize, streamLength - MagicSize).CopyTo(streamBuffer);
                streamLength -= MagicSize;
                continue;
            }

            if (streamLength < requiredSize) return false;

            streamBuffer.AsSpan(0, requiredSize).CopyTo(packetDestination);
            packetLength = requiredSize;

            int remaining = streamLength - requiredSize;
            if (remaining > 0)
                streamBuffer.AsSpan(requiredSize, remaining).CopyTo(streamBuffer);
            streamLength = remaining;
            return true;
        }

        return false;
    }

    private static bool TryResyncStream(byte[] streamBuffer, ref int streamLength)
    {
        int syncIndex = DisconnectedResult;
        for (var i = 1; i <= streamLength - MagicSize; i++)
        {
            Span<byte> source = streamBuffer.AsSpan(i, MagicSize);
            if (BinaryPrimitives.ReadUInt32LittleEndian(source) != LanPackets.Magic) continue;
            syncIndex = i;
            break;
        }

        if (syncIndex > 0)
        {
            streamBuffer.AsSpan(syncIndex, streamLength - syncIndex).CopyTo(streamBuffer);
            streamLength -= syncIndex;
            return true;
        }

        int keep = Math.Min(streamLength, MagicSize - 1);
        streamBuffer.AsSpan(streamLength - keep, keep).CopyTo(streamBuffer);
        streamLength = keep;
        return false;
    }
}
