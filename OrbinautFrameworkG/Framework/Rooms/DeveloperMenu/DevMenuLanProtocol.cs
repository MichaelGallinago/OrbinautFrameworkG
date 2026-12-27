using System.Net;
using Framework.Network;
using Framework.Player.Enums;
using Framework.Save;
using Framework.Window;

namespace Framework.Rooms.DeveloperMenu;

/// <summary>
///     Encapsulates network transport polling, packet dispatching, and message serialisation for DevMenu LAN lobbies.
/// </summary>
public static class DevMenuLanProtocol
{
    private const int SendBufferSize = 64;
    private const int ReceiveBufferSize = 128;
    private const int SteamJoinRetryInterval = 30;
    private const int BroadcastInterval = 60;
    private const int InvalidSlot = -1;

    private static readonly byte[] SendBuffer = new byte[SendBufferSize];
    private static readonly byte[] ReceiveBuffer = new byte[ReceiveBufferSize];
    private static EndPoint _pollEndPoint = new IPEndPoint(IPAddress.Any, 0);
    private static int _broadcastTimer;
    private static LanViewSize _lastSentLobbyViewSize;

    public static void Reset()
    {
        _broadcastTimer = 0;
        _lastSentLobbyViewSize = default;
    }

    public static void SendClientSearch(DevMenuLanEndpoint targetEndpoint)
    {
        Span<byte> span = SendBuffer;
        int length = LanPackets.WriteDiscover(span);
        if (length <= 0) return;

        if (targetEndpoint.IsAutoLan ||
            !targetEndpoint.TryResolveEndPoint(out IPEndPoint? endPoint) ||
            endPoint is null)
            LanTransport.Broadcast(span[..length]);
        else
            LanTransport.SendTo(span[..length], endPoint);
    }

    public static void SendClientCharacterSelect(byte slotIndex, byte characterIndex)
    {
        if (LanSession.RemoteEndPoint is null) return;
        Span<byte> span = SendBuffer;
        int length = LanPackets.WriteCharacterSelect(span, slotIndex, characterIndex);
        if (length > 0)
            LanTransport.SendTo(span[..length], LanSession.RemoteEndPoint);
    }

    public static void BroadcastLobbyState()
    {
        Span<byte> state = SendBuffer;
        int length = LanPackets.WriteLobbyState(
            state,
            LanSession.StageIndex,
            LanSession.HostTickRate,
            LanSession.GetSlotMask(),
            (byte)LanSession.GetSlotCharacter(0),
            (byte)LanSession.GetSlotCharacter(1),
            (byte)LanSession.GetSlotCharacter(2),
            (byte)LanSession.GetSlotCharacter(3));

        if (length <= 0) return;

        LanTransport.SendToConnectedClients(state[..length]);
    }

    public static void BroadcastGameStart()
    {
        Span<LanViewSize> viewSizes = stackalloc LanViewSize[LanSession.MaxPlayers];
        for (var i = 0; i < LanSession.MaxPlayers; i++)
            viewSizes[i] = LanSession.GetSlotViewSize(i);

        Span<byte> span = SendBuffer;
        int length = LanPackets.WriteGameStart(
            span,
            LanSession.StageIndex,
            LanSession.RandomSeed,
            LanSession.HostTickRate,
            (byte)LanSession.PlayerCount,
            (byte)LanSession.GetSlotCharacter(0),
            (byte)LanSession.GetSlotCharacter(1),
            (byte)LanSession.GetSlotCharacter(2),
            (byte)LanSession.GetSlotCharacter(3),
            viewSizes);

        if (length <= 0) return;

        LanTransport.SendToConnectedClients(span[..length]);
    }

    public static void PollNetwork(
        DevMenu menu,
        Game game,
        DevMenuLanEndpoint targetEndpoint,
        Action onLobbyChanged)
    {
        LanTransport.Poll();

        if (!LanTransport.IsOpen) return;

        UpdatePeriodicBroadcasts(game, targetEndpoint);

        while (true)
        {
            Span<byte> span = ReceiveBuffer;
            int bytes = LanTransport.Receive(span, ref _pollEndPoint);
            if (bytes <= 0) break;

            if (ShouldIgnorePacketFromSelf())
                continue;

            if (!LanPackets.TryReadHeader(span[..bytes], out LanPacketType type))
                continue;

            DispatchPacket(menu, game, type, span[..bytes], onLobbyChanged);

            if (LanSession.State == LanState.InGame || !LanTransport.IsOpen) return;
        }

        SyncClientLobbyViewSize();
    }

    private static void SendClientViewSize(byte slotIndex, LanViewSize viewSize)
    {
        if (LanSession.RemoteEndPoint is null) return;
        Span<byte> span = SendBuffer;
        int length = LanPackets.WriteViewSize(span, slotIndex, viewSize);
        if (length > 0)
            LanTransport.SendTo(span[..length], LanSession.RemoteEndPoint);
    }

    private static void UpdatePeriodicBroadcasts(Game game, DevMenuLanEndpoint targetEndpoint)
    {
        _broadcastTimer++;

        if (LanSession.Mode == NetworkMode.Steam)
        {
            switch (LanSession.Role)
            {
                case LanRole.Client when LanSession.State == LanState.Searching && SteamTransport.IsOpen:
                {
                    if (_broadcastTimer % SteamJoinRetryInterval != 0) return;
                    SendClientJoinRequest(SteamTransport.HostEndPoint);
                    break;
                }
                case LanRole.Host when LanSession.State == LanState.Connected:
                {
                    if (_broadcastTimer % BroadcastInterval == 0)
                        BroadcastLobbyState();
                    break;
                }
            }

            return;
        }

        switch (LanSession.Role)
        {
            case LanRole.Host when LanSession.State is LanState.Hosting or LanState.Connected:
            {
                if (_broadcastTimer % BroadcastInterval == 0)
                    SendHostBeacon(game);
                break;
            }
            case LanRole.Client when LanSession.State == LanState.Searching:
            {
                if (_broadcastTimer % BroadcastInterval == 0)
                    SendClientSearch(targetEndpoint);
                break;
            }
        }
    }

    private static void SendHostBeacon(Game game)
    {
        Span<byte> span = SendBuffer;
        int length = WriteCurrentBeacon(game, span);
        if (length > 0)
            LanTransport.BroadcastBeacon(span[..length]);
    }

    private static int WriteCurrentBeacon(Game game, Span<byte> buffer) =>
        LanPackets.WriteBeacon(
            buffer,
            LanSession.DefaultPort,
            game.PhysicsTickRate,
            LanSession.StageIndex,
            (byte)LanSession.GetSlotCharacter(0));

    private static bool ShouldIgnorePacketFromSelf() =>
        LanSession.Role == LanRole.Host &&
        _pollEndPoint is IPEndPoint sender &&
        IPAddress.IsLoopback(sender.Address) &&
        sender.Port == LanSession.DefaultPort;

    private static void DispatchPacket(
        DevMenu menu,
        Game game,
        LanPacketType type,
        ReadOnlySpan<byte> packet,
        Action onLobbyChanged)
    {
        switch (type)
        {
            case LanPacketType.Discover: HandleDiscover(game); break;
            case LanPacketType.Beacon: HandleBeacon(packet, onLobbyChanged); break;
            case LanPacketType.JoinRequest: HandleJoinRequest(game, packet, onLobbyChanged); break;
            case LanPacketType.JoinAccept: HandleJoinAccept(game, packet, onLobbyChanged); break;
            case LanPacketType.LobbyState: HandleLobbyState(game, packet, onLobbyChanged); break;
            case LanPacketType.CharacterSelect: HandleCharacterSelect(packet, onLobbyChanged); break;
            case LanPacketType.ViewSize: HandleViewSize(packet); break;
            case LanPacketType.GameStart: HandleGameStart(menu, game, packet); break;
            case LanPacketType.Disconnect: HandleDisconnect(game, onLobbyChanged); break;
        }
    }

    private static void HandleDisconnect(Game game, Action onLobbyChanged)
    {
        switch (LanSession.Role)
        {
            case LanRole.Host:
            {
                for (var i = 1; i < LanSession.MaxPlayers; i++)
                {
                    if (!LanSession.IsSlotConnected(i) ||
                        !LanTransport.EndPointsEqual(LanSession.GetClientEndPoint(i), _pollEndPoint)) continue;

                    LanTransport.DisconnectSlot(i);
                    LanSession.SetSlotConnected(i, false);
                    LanSession.SetClientEndPoint(i, null);
                    LanSession.PlayerCount = LanSession.CountConnectedPlayers();
                    BroadcastLobbyState();
                    onLobbyChanged();
                    break;
                }

                break;
            }
            case LanRole.Client:
                LanSession.ResetClientToIdle();
                Reset();
                LanTransport.Close();
                game.ClearLevelDataAll();
                onLobbyChanged();
                break;
        }
    }

    private static void HandleDiscover(Game game)
    {
        if (LanSession.Role != LanRole.Host) return;

        Span<byte> reply = SendBuffer;
        int length = WriteCurrentBeacon(game, reply);

        if (length > 0)
            LanTransport.SendTo(reply[..length], _pollEndPoint);
    }

    private static void HandleBeacon(ReadOnlySpan<byte> packet, Action onLobbyChanged)
    {
        if (LanSession.Role != LanRole.Client || LanSession.State != LanState.Searching) return;

        if (!LanPackets.TryReadBeacon(
                packet, out ushort port, out int tickRate, out int stageIndex, out byte hostCharacter)) return;

        IPEndPoint hostEndPoint = ClonePollEndPoint();
        if (port > 0)
            hostEndPoint = new IPEndPoint(hostEndPoint.Address, port);

        LanSession.RemoteEndPoint = hostEndPoint;
        LanSession.SetSlotCharacter(0, (PlayerCharacter)hostCharacter);
        LanSession.StageIndex = stageIndex;
        LanSession.HostTickRate = tickRate;

        if (!LanTransport.ConnectHost(hostEndPoint)) return;

        SendClientJoinRequest(hostEndPoint);

        onLobbyChanged();
    }

    private static void HandleJoinRequest(Game game, ReadOnlySpan<byte> packet, Action onLobbyChanged)
    {
        if (LanSession.Role != LanRole.Host) return;
        if (!LanPackets.TryReadJoinRequest(packet, out byte clientCharacter, out LanViewSize clientViewSize)) return;

        IPEndPoint incomingEndPoint = ClonePollEndPoint();
        int assignedSlot = FindOrAssignSlot(incomingEndPoint);
        if (assignedSlot == InvalidSlot) return;

        LanTransport.PromotePendingToSlot(assignedSlot, incomingEndPoint);

        LanSession.SetSlotConnected(assignedSlot, true);
        LanSession.SetSlotCharacter(assignedSlot, (PlayerCharacter)clientCharacter);
        LanSession.SetSlotViewSize(assignedSlot, clientViewSize);
        LanSession.SetClientEndPoint(assignedSlot, incomingEndPoint);
        LanSession.PlayerCount = LanSession.CountConnectedPlayers();
        LanSession.State = LanState.Connected;
        LanSession.RandomSeed = Environment.TickCount;
        LanSession.HostTickRate = game.PhysicsTickRate;

        SendJoinAccept(incomingEndPoint, (byte)assignedSlot);
        BroadcastLobbyState();
        onLobbyChanged();
    }

    private static void SendJoinAccept(IPEndPoint incomingEndPoint, byte assignedSlot)
    {
        Span<byte> accept = SendBuffer;
        int length = LanPackets.WriteJoinAccept(
            accept,
            assignedSlot,
            LanSession.StageIndex,
            LanSession.HostTickRate,
            LanSession.RandomSeed,
            LanSession.GetSlotMask(),
            (byte)LanSession.GetSlotCharacter(0),
            (byte)LanSession.GetSlotCharacter(1),
            (byte)LanSession.GetSlotCharacter(2),
            (byte)LanSession.GetSlotCharacter(3));

        if (length > 0)
            LanTransport.SendTo(accept[..length], incomingEndPoint);
    }

    private static void HandleJoinAccept(Game game, ReadOnlySpan<byte> packet, Action onLobbyChanged)
    {
        if (LanSession.Role != LanRole.Client) return;

        if (!LanPackets.TryReadJoinAccept(
                packet,
                out byte assignedIndex,
                out int stageIndex,
                out int tickRate,
                out int seed,
                out byte slotMask,
                out byte slot0Character,
                out byte slot1Character,
                out byte slot2Character,
                out byte slot3Character)) return;

        IPEndPoint hostEndPoint = ClonePollEndPoint();
        LanSession.RemoteEndPoint = hostEndPoint;
        LanSession.LocalPlayerIndex = assignedIndex;
        LanSession.RandomSeed = seed;
        LanSession.State = LanState.Connected;

        ApplyClientLobbyState(
            game, stageIndex, tickRate, slotMask,
            slot0Character, slot1Character, slot2Character, slot3Character);

        onLobbyChanged();
    }

    private static void HandleLobbyState(Game game, ReadOnlySpan<byte> packet, Action onLobbyChanged)
    {
        if (LanSession.Role != LanRole.Client) return;

        if (!LanPackets.TryReadLobbyState(
                packet,
                out int stageIndex,
                out int tickRate,
                out byte slotMask,
                out byte slot0Character,
                out byte slot1Character,
                out byte slot2Character,
                out byte slot3Character)) return;

        ApplyClientLobbyState(
            game, stageIndex, tickRate, slotMask,
            slot0Character, slot1Character, slot2Character, slot3Character);

        onLobbyChanged();
    }

    private static void ApplyClientLobbyState(
        Game game,
        int stageIndex,
        int tickRate,
        byte slotMask,
        byte slot0Character,
        byte slot1Character,
        byte slot2Character,
        byte slot3Character)
    {
        LanSession.StageIndex = stageIndex;
        LanSession.HostTickRate = tickRate;
        LanSession.ApplySlotMask(slotMask);
        ApplySlotCharacters(slot0Character, slot1Character, slot2Character, slot3Character);
        LanSession.PlayerCount = LanSession.CountConnectedPlayers();

        game.SetPhysicsTickRate(tickRate);
        Settings.SimulationRate = tickRate;
    }

    private static void HandleCharacterSelect(ReadOnlySpan<byte> packet, Action onLobbyChanged)
    {
        if (LanSession.Role != LanRole.Host) return;

        if (!LanPackets.TryReadCharacterSelect(packet, out byte slotIndex, out byte characterIndex)) return;
        if (!LanSession.IsSlotConnected(slotIndex)) return;

        LanSession.SetSlotCharacter(slotIndex, (PlayerCharacter)characterIndex);
        BroadcastLobbyState();
        onLobbyChanged();
    }

    private static void HandleViewSize(ReadOnlySpan<byte> packet)
    {
        if (LanSession.Role != LanRole.Host) return;

        if (!LanPackets.TryReadViewSize(packet, out byte slotIndex, out LanViewSize viewSize)) return;
        if (slotIndex == 0 || !LanSession.IsSlotConnected(slotIndex)) return;

        LanSession.SetSlotViewSize(slotIndex, viewSize);
    }

    private static void HandleGameStart(DevMenu menu, Game game, ReadOnlySpan<byte> packet)
    {
        if (LanSession.Role != LanRole.Client) return;

        Span<LanViewSize> viewSizes = stackalloc LanViewSize[LanSession.MaxPlayers];
        if (!LanPackets.TryReadGameStart(
                packet,
                out int stageIndex,
                out int seed,
                out int tickRate,
                out byte playerCount,
                out byte slot0Character,
                out byte slot1Character,
                out byte slot2Character,
                out byte slot3Character,
                viewSizes)) return;

        LanSession.StageIndex = stageIndex;
        LanSession.RandomSeed = seed;
        LanSession.HostTickRate = tickRate;
        LanSession.PlayerCount = playerCount;
        ApplySlotCharacters(slot0Character, slot1Character, slot2Character, slot3Character);
        for (var i = 0; i < LanSession.MaxPlayers; i++)
            LanSession.SetSlotViewSize(i, viewSizes[i]);
        LanSession.State = LanState.InGame;

        game.ClearLevelDataAll();
        game.SetPhysicsTickRate(tickRate);
        Settings.SimulationRate = tickRate;
        Room.Current.LocalPlayerIndex = LanSession.LocalPlayerIndex;
        game.Session.PlayerMain = (PlayerCharacter)slot0Character;
        game.Session.PlayerCpu = (PlayerCharacter)slot1Character;

        string nextRoom = menu.GetRoomScenePath(stageIndex);
        game.ChangeScene(nextRoom);
    }

    private static void SendClientJoinRequest(EndPoint target)
    {
        Span<byte> request = SendBuffer;
        var myCharacter = (byte)LanSession.GetSlotCharacter(LanSession.LocalPlayerIndex);
        LanViewSize localViewSize = LanSession.SanitizeViewSize(WindowManager.Resolution);
        LanSession.SetSlotViewSize(LanSession.LocalPlayerIndex, localViewSize);
        _lastSentLobbyViewSize = localViewSize;
        int length = LanPackets.WriteJoinRequest(request, myCharacter, localViewSize);
        if (length > 0)
            LanTransport.SendTo(request[..length], target);
    }

    private static void SyncClientLobbyViewSize()
    {
        if (LanSession.Role != LanRole.Client || LanSession.State != LanState.Connected) return;

        LanViewSize currentViewSize = LanSession.SanitizeViewSize(WindowManager.Resolution);
        if (currentViewSize == _lastSentLobbyViewSize) return;

        LanSession.SetSlotViewSize(LanSession.LocalPlayerIndex, currentViewSize);
        SendClientViewSize((byte)LanSession.LocalPlayerIndex, currentViewSize);
        _lastSentLobbyViewSize = currentViewSize;
    }

    private static void ApplySlotCharacters(
        byte slot0Character,
        byte slot1Character,
        byte slot2Character,
        byte slot3Character)
    {
        LanSession.SetSlotCharacter(0, (PlayerCharacter)slot0Character);
        LanSession.SetSlotCharacter(1, (PlayerCharacter)slot1Character);
        LanSession.SetSlotCharacter(2, (PlayerCharacter)slot2Character);
        LanSession.SetSlotCharacter(3, (PlayerCharacter)slot3Character);
    }

    private static int FindOrAssignSlot(IPEndPoint incomingEndPoint)
    {
        for (var i = 1; i < LanSession.MaxPlayers; i++)
            if (LanSession.IsSlotConnected(i) &&
                LanTransport.EndPointsEqual(LanSession.GetClientEndPoint(i), incomingEndPoint))
                return i;

        for (var i = 1; i < LanSession.MaxPlayers; i++)
            if (!LanSession.IsSlotConnected(i))
                return i;

        return InvalidSlot;
    }

    private static IPEndPoint ClonePollEndPoint()
    {
        var endPoint = (IPEndPoint)_pollEndPoint;
        return new IPEndPoint(endPoint.Address, endPoint.Port);
    }
}
