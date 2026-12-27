#if !ENABLE_STEAMWORKS
using System.Net;

namespace Framework.Network;

public static partial class SteamTransport
{
    public static IPEndPoint HostEndPoint => SteamPacketQueue.SlotEndPoints[0];

    public static bool IsAvailable => false;

    public static bool HasActiveLobby => false;

    public static bool IsOpen => false;

    public static bool HasHostSocket => false;

    public static bool IsOverlayActive => false;

    public static ulong LocalSteamId => 0;

    public static string LocalPersonaName => string.Empty;

    public static bool EnsureInitialized(bool forceRetry = false) => false;

    public static void JoinLobby(ulong lobbyId)
    {
    }

    public static void InitializeHost()
    {
    }

    public static void InitializeClient()
    {
    }

    public static void OpenInviteOverlay()
    {
    }

    public static void CancelPendingInviteOverlay()
    {
    }

    public static void OpenFriendsOverlay()
    {
    }

    public static void SendTo(ReadOnlySpan<byte> data, EndPoint endPoint)
    {
    }

    public static void Broadcast(ReadOnlySpan<byte> data)
    {
    }

    public static void PollSockets()
    {
    }

    public static void Poll()
    {
    }

    public static int Receive(Span<byte> buffer, ref EndPoint remoteEndPoint) => 0;

    public static void DisconnectSlot(int slot)
    {
    }

    public static void PromoteSlot(int slot, EndPoint endPoint)
    {
    }

    public static void Close()
    {
    }

    public static void Shutdown()
    {
    }

    public static void ConnectHost(ulong hostSteamId, bool preserveLobby = false)
    {
    }

    public static event Action? OnLobbyInviteAccepted
    {
        add { }
        remove { }
    }
}
#endif
