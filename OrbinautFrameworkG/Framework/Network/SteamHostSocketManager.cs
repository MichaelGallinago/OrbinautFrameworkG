#if ENABLE_STEAMWORKS
using Steamworks;
using Steamworks.Data;

namespace Framework.Network;

/// <summary>
///     Handles incoming Steam Datagram Relay host connections, slot mapping, and packet reception.
/// </summary>
public sealed class SteamHostSocketManager : SocketManager
{
    public override void OnConnecting(Connection connection, ConnectionInfo info)
    {
        base.OnConnecting(connection, info);
        int slot = SteamTransport.AssignOrFindSlot(connection);
        if (slot > 0)
            _ = connection.Accept();
        else
            _ = connection.Close();
    }

    public override void OnConnected(Connection connection, ConnectionInfo info)
    {
        base.OnConnected(connection, info);
        int slot = SteamTransport.AssignOrFindSlot(connection);
        if (slot > 0)
            AssignSlotSession(slot);
    }

    public override void OnDisconnected(Connection connection, ConnectionInfo info)
    {
        base.OnDisconnected(connection, info);
        int disconnectedSlot = SteamTransport.ReleaseSlotForDisconnected(connection);
        if (disconnectedSlot <= 0) return;

        LanSession.SetSlotConnected(disconnectedSlot, false);
        LanSession.SetClientEndPoint(disconnectedSlot, null);
        LanSession.PlayerCount = LanSession.CountConnectedPlayers();
        SteamPacketQueue.EnqueueDisconnect(disconnectedSlot);
    }

    public override void OnMessage(
        Connection connection,
        NetIdentity identity,
        IntPtr data,
        int size,
        long messageNum,
        long recvTime,
        int channel)
    {
        int slot = SteamTransport.GetOrAssignSlotForMessage(connection, out bool assignedNewSlot);
        if (assignedNewSlot)
            AssignSlotSession(slot);

        if (slot > 0)
            SteamPacketQueue.EnqueuePacket(slot, data, size);
    }

    private static void AssignSlotSession(int slot)
    {
        LanSession.SetSlotConnected(slot, true);
        LanSession.SetClientEndPoint(slot, SteamPacketQueue.SlotEndPoints[slot]);
        LanSession.PlayerCount = LanSession.CountConnectedPlayers();
    }
}
#endif
