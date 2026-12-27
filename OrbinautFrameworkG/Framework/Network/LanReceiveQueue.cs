using System.Net;
using System.Net.Sockets;

namespace Framework.Network;

/// <summary>
///     Manages the background I/O receive thread and bounded ring buffer queue for LAN packets.
/// </summary>
public static class LanReceiveQueue
{
    private const int ReceiveQueueCapacity = 64;
    private const int ReceivePacketCapacity = 256;
    private const string ThreadName = "Orbinaut_NetworkIO";
    private const int ThreadJoinTimeoutMilliseconds = 150;
    private const int IdleWaitMilliseconds = 5;
    private const int SelectTimeoutMicroseconds = 5_000;

    private static readonly QueuedLanPacket[] ReceiveQueue = CreateReceiveQueue();
    private static readonly Lock ReceiveQueueLock = new();
    private static readonly AutoResetEvent IoWake = new(false);

    private static volatile bool _ioRunning;
    private static int _receiveQueueHead;
    private static int _receiveQueueCount;
    private static Thread? _ioThread;

    public static bool IsBackgroundIoActive => _ioRunning;

    public static void StartBackgroundIo()
    {
        if (_ioRunning) return;
        _ioRunning = true;
        _ioThread = new Thread(IoThreadLoop)
        {
            Name = ThreadName,
            IsBackground = true,
            Priority = ThreadPriority.AboveNormal
        };
        _ioThread.Start();
    }

    public static void StopBackgroundIo()
    {
        if (!_ioRunning && _ioThread is null) return;
        _ioRunning = false;
        IoWake.Set();
        if (_ioThread is null) return;

        if (_ioThread.IsAlive)
            _ioThread.Join(ThreadJoinTimeoutMilliseconds);
        _ioThread = null;
    }

    public static void Clear()
    {
        lock (ReceiveQueueLock)
        {
            _receiveQueueHead = 0;
            _receiveQueueCount = 0;
        }
    }

    public static int Dequeue(Span<byte> buffer, ref EndPoint remoteEndPoint)
    {
        lock (ReceiveQueueLock)
        {
            if (_receiveQueueCount == 0) return 0;

            ref QueuedLanPacket packet = ref ReceiveQueue[_receiveQueueHead];
            int length = Math.Min(packet.Length, buffer.Length);
            packet.Data.AsSpan(0, length).CopyTo(buffer);
            if (packet.Address is not null)
            {
                packet.SlotEndPoint.Address = packet.Address;
                packet.SlotEndPoint.Port = packet.Port;
                remoteEndPoint = packet.SlotEndPoint;
            }
            else if (packet.FallbackEndPoint is not null)
            {
                remoteEndPoint = packet.FallbackEndPoint;
            }

            _receiveQueueHead = (_receiveQueueHead + 1) % ReceiveQueueCapacity;
            _receiveQueueCount--;
            return length;
        }
    }

    private static QueuedLanPacket[] CreateReceiveQueue()
    {
        var queue = new QueuedLanPacket[ReceiveQueueCapacity];
        for (var i = 0; i < ReceiveQueueCapacity; i++)
            queue[i] = new QueuedLanPacket
            {
                Data = new byte[ReceivePacketCapacity],
                SlotEndPoint = new IPEndPoint(IPAddress.Any, 0)
            };
        return queue;
    }

    private static bool IsFull()
    {
        lock (ReceiveQueueLock)
        {
            return _receiveQueueCount >= ReceiveQueueCapacity;
        }
    }

    private static void Enqueue(ReadOnlySpan<byte> data, EndPoint remoteEndPoint)
    {
        lock (ReceiveQueueLock)
        {
            if (_receiveQueueCount >= ReceiveQueueCapacity) return;

            int tail = (_receiveQueueHead + _receiveQueueCount) % ReceiveQueueCapacity;
            ref QueuedLanPacket packet = ref ReceiveQueue[tail];
            packet.Length = Math.Min(data.Length, ReceivePacketCapacity);
            data[..packet.Length].CopyTo(packet.Data);
            if (remoteEndPoint is IPEndPoint ipEndPoint)
            {
                packet.Address = ipEndPoint.Address;
                packet.Port = ipEndPoint.Port;
                packet.FallbackEndPoint = null;
            }
            else
            {
                packet.Address = null;
                packet.Port = 0;
                packet.FallbackEndPoint = remoteEndPoint;
            }

            _receiveQueueCount++;
        }
    }

    private static void IoThreadLoop()
    {
        var temporaryBuffer = new byte[ReceivePacketCapacity];
        var readSockets = new List<Socket>(16);
        EndPoint temporaryEndPoint = new IPEndPoint(IPAddress.Any, 0);

        while (_ioRunning)
        {
            var hadActivity = false;

            if (LanSession.Mode == NetworkMode.Steam)
            {
                SteamTransport.PollSockets();
                if (!hadActivity) IoWake.WaitOne(IdleWaitMilliseconds);
                continue;
            }

            while (_ioRunning && !IsFull())
            {
                int bytes = LanTransport.ReceiveFromSockets(temporaryBuffer, ref temporaryEndPoint);
                if (bytes <= 0) break;
                hadActivity = true;
                Enqueue(temporaryBuffer.AsSpan(0, bytes), temporaryEndPoint);
            }

            if (hadActivity) continue;

            LanTransport.CollectActiveSockets(readSockets);
            if (readSockets.Count == 0)
            {
                IoWake.WaitOne(IdleWaitMilliseconds);
                continue;
            }

            try
            {
                Socket.Select(readSockets, null, null, SelectTimeoutMicroseconds);
            }
            catch (Exception exception) when (exception is SocketException or ObjectDisposedException)
            {
                IoWake.WaitOne(1);
            }
        }
    }

    private struct QueuedLanPacket
    {
        public byte[] Data;
        public int Length;
        public IPAddress? Address;
        public int Port;
        public IPEndPoint SlotEndPoint;
        public EndPoint? FallbackEndPoint;
    }
}
