using System.Net;
using System.Runtime.InteropServices;

namespace Framework.Network;

/// <summary>
///     Manages virtual slot endpoints and the thread-safe incoming packet ring buffer for Steam SDR transport.
/// </summary>
public static class SteamPacketQueue
{
    private const int QueueCapacity = 64;
    private const int PacketCapacity = 256;

    public static readonly IPEndPoint[] SlotEndPoints =
    [
        new(IPAddress.Loopback, 10000),
        new(IPAddress.Loopback, 10001),
        new(IPAddress.Loopback, 10002),
        new(IPAddress.Loopback, 10003)
    ];

    private static readonly QueuedPacket[] PacketQueue = CreatePacketQueue();
    private static readonly Lock QueueLock = new();

    private static int _queueHead;
    private static int _queueTail;
    private static int _queueCount;

    public static void Clear()
    {
        lock (QueueLock)
        {
            _queueHead = 0;
            _queueTail = 0;
            _queueCount = 0;
        }
    }

    public static void EnqueuePacket(int slot, IntPtr data, int size)
    {
        if (size is <= 0 or > PacketCapacity) return;

        lock (QueueLock)
        {
            if (_queueCount >= QueueCapacity) return;

            ref QueuedPacket packet = ref PacketQueue[_queueTail];
            Marshal.Copy(data, packet.Data, 0, size);
            packet.Length = size;
            packet.Slot = slot;

            _queueTail = (_queueTail + 1) % QueueCapacity;
            _queueCount++;
        }
    }

    public static void EnqueueDisconnect(int slot)
    {
        lock (QueueLock)
        {
            if (_queueCount >= QueueCapacity)
            {
                _queueHead = (_queueHead + 1) % QueueCapacity;
                _queueCount--;
            }

            ref QueuedPacket packet = ref PacketQueue[_queueTail];
            packet.Length = LanPackets.WriteDisconnect(packet.Data);
            packet.Slot = slot;

            _queueTail = (_queueTail + 1) % QueueCapacity;
            _queueCount++;
        }
    }

    public static int Dequeue(Span<byte> buffer, ref EndPoint remoteEndPoint)
    {
        lock (QueueLock)
        {
            if (_queueCount == 0) return 0;

            ref QueuedPacket packet = ref PacketQueue[_queueHead];
            int length = Math.Min(packet.Length, buffer.Length);
            packet.Data.AsSpan(0, length).CopyTo(buffer);

            if ((uint)packet.Slot < (uint)SlotEndPoints.Length)
                remoteEndPoint = SlotEndPoints[packet.Slot];

            _queueHead = (_queueHead + 1) % QueueCapacity;
            _queueCount--;
            return length;
        }
    }

    private static QueuedPacket[] CreatePacketQueue()
    {
        var queue = new QueuedPacket[QueueCapacity];
        for (var i = 0; i < QueueCapacity; i++)
            queue[i] = new QueuedPacket { Data = new byte[PacketCapacity] };
        return queue;
    }

    private struct QueuedPacket
    {
        public byte[] Data;
        public int Length;
        public int Slot;
    }
}
