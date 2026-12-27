#if ENABLE_STEAMWORKS
using Framework.Window;
using Steamworks;
using Steamworks.Data;

namespace Framework.Network;

public sealed class SteamClientConnectionManager : ConnectionManager
{
    public override void OnConnected(ConnectionInfo info)
    {
        base.OnConnected(info);
        LanSession.SetSlotConnected(0, true);
        LanSession.SetClientEndPoint(0, SteamPacketQueue.SlotEndPoints[0]);

        Span<byte> request = stackalloc byte[LanPackets.JoinRequestSize];
        var localCharacter = (byte)LanSession.GetSlotCharacter(LanSession.LocalPlayerIndex);
        LanViewSize localViewSize = LanSession.SanitizeViewSize(WindowManager.Resolution);
        LanSession.SetSlotViewSize(LanSession.LocalPlayerIndex, localViewSize);
        int length = LanPackets.WriteJoinRequest(request, localCharacter, localViewSize);
        if (length <= 0) return;

        unsafe
        {
            fixed (byte* pointer = request)
            {
                _ = Connection.SendMessage((IntPtr)pointer, length, SteamTransport.DefaultSendType);
            }
        }
    }

    public override void OnDisconnected(ConnectionInfo info)
    {
        base.OnDisconnected(info);
        LanSession.SetSlotConnected(0, false);
        SteamPacketQueue.EnqueueDisconnect(0);
    }

    public override void OnMessage(IntPtr data, int size, long messageNum, long recvTime, int channel) =>
        SteamPacketQueue.EnqueuePacket(0, data, size);
}
#endif
