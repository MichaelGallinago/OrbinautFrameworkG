#if ENABLE_STEAMWORKS
using System.Net;
using Steamworks.Data;

namespace Framework.Network;

/// <summary>
///     Manages Steam Datagram Relay host slot connections and packet transmission.
/// </summary>
public static class SteamHostConnections
{
    private const int InvalidSlot = -1;

    private static readonly Lock SlotLock = new();
    private static readonly Connection[] ClientConnections = new Connection[LanSession.MaxPlayers];

    public static void Clear()
    {
        lock (SlotLock)
        {
            Array.Clear(ClientConnections);
        }
    }

    public static void CloseAll()
    {
        Span<Connection> toClose = stackalloc Connection[LanSession.MaxPlayers];
        var count = 0;

        lock (SlotLock)
        {
            for (var i = 0; i < LanSession.MaxPlayers; i++)
            {
                if (ClientConnections[i].Id == 0) continue;
                toClose[count++] = ClientConnections[i];
                ClientConnections[i] = default;
            }
        }

        for (var i = 0; i < count; i++)
            TryCloseConnection(toClose[i]);
    }

    public static unsafe void SendRaw(Connection connection, ReadOnlySpan<byte> data)
    {
        fixed (byte* pointer = data)
        {
            _ = connection.SendMessage((IntPtr)pointer, data.Length, SteamTransport.DefaultSendType);
        }
    }

    public static void SendToEndPoint(ReadOnlySpan<byte> data, EndPoint endPoint)
    {
        for (var i = 1; i < LanSession.MaxPlayers; i++)
        {
            if (!LanTransport.EndPointsEqual(SteamPacketQueue.SlotEndPoints[i], endPoint)) continue;

            Connection clientConnection;
            lock (SlotLock)
            {
                clientConnection = ClientConnections[i];
                if (!LanSession.IsSlotConnected(i) && clientConnection.Id == 0) return;
            }

            if (clientConnection.Id == 0) return;

            SendRaw(clientConnection, data);
            return;
        }
    }

    public static unsafe void Broadcast(ReadOnlySpan<byte> data)
    {
        fixed (byte* pointer = data)
        {
            var dataPointer = (IntPtr)pointer;
            lock (SlotLock)
            {
                for (var i = 1; i < LanSession.MaxPlayers; i++)
                    if (LanSession.IsSlotConnected(i) && ClientConnections[i].Id != 0)
                        _ = ClientConnections[i].SendMessage(dataPointer, data.Length, SteamTransport.DefaultSendType);
            }
        }
    }

    public static void DisconnectSlot(int slot)
    {
        if ((uint)slot >= LanSession.MaxPlayers) return;

        Connection connection;
        lock (SlotLock)
        {
            connection = ClientConnections[slot];
            ClientConnections[slot] = default;
        }

        TryCloseConnection(connection);
    }

    public static void PromoteSlot(int slot, EndPoint endPoint)
    {
        if ((uint)slot >= LanSession.MaxPlayers) return;

        for (var i = 1; i < LanSession.MaxPlayers; i++)
        {
            if (!LanTransport.EndPointsEqual(SteamPacketQueue.SlotEndPoints[i], endPoint)) continue;

            if (i != slot)
            {
                Connection staleConnection;
                lock (SlotLock)
                {
                    staleConnection = ClientConnections[slot];
                    ClientConnections[slot] = ClientConnections[i];
                    ClientConnections[i] = default;
                }

                TryCloseConnection(staleConnection);
                LanSession.SetSlotConnected(i, false);
                LanSession.SetClientEndPoint(i, null);
            }

            LanSession.SetSlotConnected(slot, true);
            LanSession.SetClientEndPoint(slot, SteamPacketQueue.SlotEndPoints[slot]);
            return;
        }
    }

    public static int AssignOrFindSlot(Connection connection) => GetOrAssignSlotForMessage(connection, out _);

    public static int ReleaseSlotForDisconnected(Connection connection)
    {
        lock (SlotLock)
        {
            for (var i = 1; i < LanSession.MaxPlayers; i++)
            {
                if (ClientConnections[i].Id != connection.Id) continue;
                ClientConnections[i] = default;
                return i;
            }
        }

        return InvalidSlot;
    }

    public static int GetOrAssignSlotForMessage(Connection connection, out bool assignedNewSlot)
    {
        assignedNewSlot = false;
        lock (SlotLock)
        {
            int slot = FindSlotByConnectionLocked(connection);
            if (slot >= 0) return slot;

            slot = FindFreeSlotLocked();
            if (slot <= 0) return slot;

            ClientConnections[slot] = connection;
            assignedNewSlot = true;

            return slot;
        }
    }

    private static void TryCloseConnection(Connection connection)
    {
        if (connection.Id == 0) return;

        try
        {
            connection.Close();
        }
        catch (Exception exception)
        {
            _ = exception;
        }
    }

    private static int FindFreeSlotLocked()
    {
        for (var i = 1; i < LanSession.MaxPlayers; i++)
            if (!LanSession.IsSlotConnected(i) && ClientConnections[i].Id == 0)
                return i;

        return InvalidSlot;
    }

    private static int FindSlotByConnectionLocked(Connection connection)
    {
        for (var i = 1; i < LanSession.MaxPlayers; i++)
            if (ClientConnections[i].Id == connection.Id)
                return i;

        return InvalidSlot;
    }
}
#endif
