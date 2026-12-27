using System.Net;

namespace Framework.Network;

/// <summary>
///     Manages the background network send thread and bounded pre-allocated ring buffer for non-blocking LAN packet
///     transmission.
/// </summary>
public static class LanSendQueue
{
    private const string ThreadName = "Orbinaut_NetworkSend";
    private const int SendQueueCapacity = 128;
    private const int SendPacketCapacity = 256;
    private const int ThreadJoinTimeoutMilliseconds = 150;
    private const int DrainTimeoutMilliseconds = 100;
    private const int IdleWaitMilliseconds = 10;

    private static readonly QueuedSendPacket[] SendQueue = CreateSendQueue();
    private static readonly Lock SendQueueLock = new();
    private static readonly AutoResetEvent SendWake = new(false);
    private static readonly ManualResetEventSlim SendDrained = new(true);

    private static volatile bool _running;
    private static int _sendQueueHead;
    private static int _sendQueueCount;
    private static Thread? _sendThread;

    /// <summary>
    ///     Starts the dedicated background network send thread.
    /// </summary>
    public static void Start()
    {
        if (_running) return;
        _running = true;
        _sendThread = new Thread(SendThreadLoop)
        {
            Name = ThreadName,
            IsBackground = true,
            Priority = ThreadPriority.AboveNormal
        };
        _sendThread.Start();
    }

    /// <summary>
    ///     Queues packet bytes for asynchronous background transmission when the send worker is active.
    /// </summary>
    /// <param name="data">The packet payload to transmit.</param>
    /// <param name="endPoint">The destination endpoint.</param>
    /// <returns><c>true</c> if the packet was queued; <c>false</c> if immediate fallback sending is required.</returns>
    public static bool TryEnqueue(ReadOnlySpan<byte> data, EndPoint endPoint)
    {
        if (!_running || data.IsEmpty || data.Length > SendPacketCapacity) return false;

        lock (SendQueueLock)
        {
            if (!_running || _sendQueueCount >= SendQueueCapacity) return false;

            int tail = (_sendQueueHead + _sendQueueCount) % SendQueueCapacity;
            ref QueuedSendPacket packet = ref SendQueue[tail];
            packet.Length = data.Length;
            data.CopyTo(packet.Data);

            if (endPoint is IPEndPoint ipEndPoint)
            {
                packet.Address = ipEndPoint.Address;
                packet.Port = ipEndPoint.Port;
                packet.FallbackEndPoint = null;
            }
            else
            {
                packet.Address = null;
                packet.Port = 0;
                packet.FallbackEndPoint = endPoint;
            }

            _sendQueueCount++;
            SendDrained.Reset();
        }

        SendWake.Set();
        return true;
    }

    /// <summary>
    ///     Waits briefly for queued packets to drain, then stops the background send worker thread.
    /// </summary>
    public static void StopAndDrain()
    {
        if (!_running && _sendThread is null) return;

        SendWake.Set();
        SendDrained.Wait(DrainTimeoutMilliseconds);

        _running = false;
        SendWake.Set();
        if (_sendThread is not null && _sendThread.IsAlive)
            _sendThread.Join(ThreadJoinTimeoutMilliseconds);
        _sendThread = null;
        Clear();
    }

    /// <summary>
    ///     Clears all pending packets from the send queue.
    /// </summary>
    public static void Clear()
    {
        lock (SendQueueLock)
        {
            _sendQueueHead = 0;
            _sendQueueCount = 0;
            SendDrained.Set();
        }
    }

    private static QueuedSendPacket[] CreateSendQueue()
    {
        var queue = new QueuedSendPacket[SendQueueCapacity];
        for (var i = 0; i < SendQueueCapacity; i++)
            queue[i] = new QueuedSendPacket
            {
                Data = new byte[SendPacketCapacity],
                SlotEndPoint = new IPEndPoint(IPAddress.Any, 0)
            };
        return queue;
    }

    private static bool TryDequeue(Span<byte> destination, out int length, ref EndPoint targetEndPoint)
    {
        lock (SendQueueLock)
        {
            if (_sendQueueCount == 0)
            {
                SendDrained.Set();
                length = 0;
                return false;
            }

            ref QueuedSendPacket packet = ref SendQueue[_sendQueueHead];
            length = packet.Length;
            packet.Data.AsSpan(0, length).CopyTo(destination);

            if (packet.Address is not null)
            {
                packet.SlotEndPoint.Address = packet.Address;
                packet.SlotEndPoint.Port = packet.Port;
                targetEndPoint = packet.SlotEndPoint;
            }
            else if (packet.FallbackEndPoint is not null)
            {
                targetEndPoint = packet.FallbackEndPoint;
            }

            _sendQueueHead = (_sendQueueHead + 1) % SendQueueCapacity;
            _sendQueueCount--;
            if (_sendQueueCount == 0)
                SendDrained.Set();
            return true;
        }
    }

    private static void SendThreadLoop()
    {
        var temporaryBuffer = new byte[SendPacketCapacity];
        EndPoint targetEndPoint = new IPEndPoint(IPAddress.Any, 0);

        while (_running)
        {
            while (_running && TryDequeue(temporaryBuffer, out int length, ref targetEndPoint))
                LanTransport.SendToImmediate(temporaryBuffer.AsSpan(0, length), targetEndPoint);

            if (_running)
                SendWake.WaitOne(IdleWaitMilliseconds);
        }
    }

    private struct QueuedSendPacket
    {
        public byte[] Data;
        public int Length;
        public IPAddress? Address;
        public int Port;
        public IPEndPoint SlotEndPoint;
        public EndPoint? FallbackEndPoint;
    }
}
