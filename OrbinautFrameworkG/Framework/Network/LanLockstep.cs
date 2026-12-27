using System.Net;
using Framework.Background;
using Framework.Core;
using Framework.Input;
using Framework.Rooms;
using Framework.Rooms.DeveloperMenu;
using Framework.Window;

namespace Framework.Network;

/// <summary>
///     Synchronises deterministic inputs across peers using fixed tick lockstep with redundancy.
/// </summary>
public static class LanLockstep
{
    private const int BufferSize = 4096;
    private const int BufferMask = BufferSize - 1;
    private const int ReceiveBufferSize = 128;
    private const int DefaultStallTimeoutFrames = 300;
    private const int DefaultTickRate = 60;
    private const int SteamMinInputDelay = 4;
    private const float SteamInputDelayRatio = 0.07f;
    private const int SteamMinMaxCatchUp = 8;
    private const float SteamCatchUpRatio = 0.15f;
    private const int LanMinInputDelay = 2;
    private const float LanInputDelayRatio = 0.0333f;
    private const int LanMinMaxCatchUp = 4;
    private const float LanCatchUpRatio = 0.07f;
    private const int MinStallTimeoutFrames = 600;
    private const int StallTimeoutSeconds = 20;
    private const int StallResendInterval = 4;

    public const uint ChecksumIntervalTicks = 30;

    private static readonly InputFrame[] PlayerBuffers = new InputFrame[LanSession.MaxPlayers * BufferSize];
    private static readonly uint[] PlayerTick = new uint[LanSession.MaxPlayers * BufferSize];
    private static readonly LanPendingViewQueue PendingViews = new();
    private static readonly LanChecksumTracker Checksums = new();

    private static readonly byte[] PacketBuffer = new byte[LanPackets.TickInputSize];
    private static readonly byte[] ReceiveBuffer = new byte[ReceiveBufferSize];
    private static EndPoint _pollEndPoint = new IPEndPoint(IPAddress.Any, 0);
    private static uint _currentTick;
    private static uint _lastSampledTick;
    private static uint _lastSampledDown;
    private static LanViewSize _lastSampledViewSize;
    private static int _lagDebt;
    private static int _stallFrames;
    private static int _stallTimeoutFrames = DefaultStallTimeoutFrames;

    /// <summary>
    ///     Number of ticks ahead input is sampled to mask network latency.
    /// </summary>
    public static uint InputDelay { get; private set; } = LanMinInputDelay;

    /// <summary>
    ///     Maximum number of ticks that can be advanced in a single frame during catch-up.
    /// </summary>
    public static int MaxCatchUpTicks { get; private set; } = LanMinMaxCatchUp;

    /// <summary>
    ///     Initialises buffers and starts the lockstep loop.
    /// </summary>
    public static void Start(Game game)
    {
        int rate = LanSession.HostTickRate > 0
            ? LanSession.HostTickRate
            : game.PhysicsTickRate > 0
                ? game.PhysicsTickRate
                : DefaultTickRate;

        if (LanSession.Mode == NetworkMode.Steam)
        {
            InputDelay = (uint)Math.Max(SteamMinInputDelay, (int)MathF.Ceiling(rate * SteamInputDelayRatio));
            MaxCatchUpTicks = Math.Max(SteamMinMaxCatchUp, (int)MathF.Ceiling(rate * SteamCatchUpRatio));
        }
        else
        {
            InputDelay = (uint)Math.Max(LanMinInputDelay, (int)MathF.Ceiling(rate * LanInputDelayRatio));
            MaxCatchUpTicks = Math.Max(LanMinMaxCatchUp, (int)MathF.Ceiling(rate * LanCatchUpRatio));
        }

        _stallTimeoutFrames = Math.Max(MinStallTimeoutFrames, rate * StallTimeoutSeconds);

        Reset();
        for (var p = 0; p < LanSession.MaxPlayers; p++)
        for (uint t = 0; t < InputDelay; t++)
            SetFrame(p, t, default);

        _lastSampledTick = InputDelay > 0 ? InputDelay - 1 : 0;
        _lastSampledViewSize = LanSession.GetSlotViewSize(LanSession.LocalPlayerIndex);
        game.Input.LockstepActive = true;
        LanTransport.StartBackgroundIo();
    }

    /// <summary>
    ///     Resets tick counters and clears input buffers.
    /// </summary>
    public static void Reset()
    {
        LanTransport.StopBackgroundIo();
        _currentTick = 0;
        _lastSampledTick = 0;
        _lastSampledDown = 0;
        _lastSampledViewSize = default;
        _lagDebt = 0;
        _stallFrames = 0;
        Array.Fill(PlayerTick, uint.MaxValue);
        Array.Clear(PlayerBuffers);
        Checksums.Clear();
        PendingViews.Clear();
    }

    /// <summary>
    ///     Executes one physics frame of network input exchange and advances deterministic ticks.
    /// </summary>
    public static void ProcessTick(Game game)
    {
        LanTransport.Poll();
        if (!PollNetwork(game)) return;

        EnsureLocalInputsSampled();

        if (!PollNetwork(game)) return;

        int ticksAdvanced = AdvanceReadyTicks(game);
        if (!LanSession.IsActive || SceneLoader.IsLoading || !game.IsInsideTree()) return;

        EnsureLocalInputsSampled();
        UpdateTickProgress(game, ticksAdvanced);
    }

    /// <summary>
    ///     Sends a disconnect notification to connected peers and resets active lockstep, transport, and session state.
    /// </summary>
    public static void DisconnectSession(Game game)
    {
        SendDisconnectPacket();
        ResetSessionState(game);
    }

    /// <summary>
    ///     Sends a disconnect notification to connected peers and redirects the game back to the LAN Dev Menu.
    /// </summary>
    public static void SendDisconnectAndAbort(Game game)
    {
        SendDisconnectPacket();
        AbortSession(game);
    }

    private static int AdvanceReadyTicks(Game game)
    {
        int maxAllowedTicks = Math.Clamp(1 + _lagDebt, 1, MaxCatchUpTicks);
        var ticksAdvanced = 0;
        while (ticksAdvanced < maxAllowedTicks && HasInputs(_currentTick))
        {
            ApplyTickFrames(game);
            game.PhysicsStep();
            if (!LanSession.IsActive || SceneLoader.IsLoading || !game.IsInsideTree())
                return ticksAdvanced;

            _currentTick++;
            ticksAdvanced++;

            if (_currentTick > 0 && _currentTick % ChecksumIntervalTicks == 0 &&
                !VerifyAndSendLocalChecksum(game, _currentTick))
                return ticksAdvanced;
        }

        return ticksAdvanced;
    }

    private static void ApplyTickFrames(Game game)
    {
        var localViewChanged = false;
        bool hasRoom = Room.HasCurrent;

        for (var p = 0; p < LanSession.MaxPlayers; p++)
        {
            if (LanSession.IsSlotConnected(p))
            {
                game.Input.SetSlot(p, GetFrame(p, _currentTick));
                if (PendingViews.TryDequeueReady(p, _currentTick, out LanViewSize viewSize))
                {
                    LanSession.SetSlotViewSize(p, viewSize);
                    if (hasRoom &&
                        Room.Current.UpdateLanViewSize(p, viewSize.Width, viewSize.Height) &&
                        p == LanSession.LocalPlayerIndex)
                        localViewChanged = true;
                }
            }

            PlayerTick[p * BufferSize + (int)(_currentTick & BufferMask)] = uint.MaxValue;
        }

        if (localViewChanged)
            Parallax.InvalidateCameraMetricsCache();
    }

    private static void UpdateTickProgress(Game game, int ticksAdvanced)
    {
        if (ticksAdvanced == 0)
        {
            _stallFrames++;
            if (_stallFrames >= _stallTimeoutFrames)
            {
                AbortSession(game);
                return;
            }

            _lagDebt = Math.Min(_lagDebt + 1, MaxCatchUpTicks);
            if (_lastSampledTick > 0 && (_stallFrames == 1 || _stallFrames % StallResendInterval == 0))
                SendLocalInput(_lastSampledTick);
        }
        else
        {
            _stallFrames = 0;
            _lagDebt = Math.Max(0, _lagDebt - (ticksAdvanced - 1));
        }
    }

    private static void EnsureLocalInputsSampled()
    {
        uint maxTargetTick = _currentTick + InputDelay;
        while (_lastSampledTick < maxTargetTick)
        {
            _lastSampledTick++;
            InputFrame localFrame = InputSystem.SampleHardwareInput(InputSystem.KeyboardSlot, _lastSampledDown);
            _lastSampledDown = localFrame.Down;

            LanViewSize currentViewSize = LanSession.SanitizeViewSize(WindowManager.Resolution);
            if (currentViewSize != _lastSampledViewSize)
            {
                _lastSampledViewSize = currentViewSize;
                PendingViews.Schedule(LanSession.LocalPlayerIndex, _lastSampledTick, currentViewSize);
                SendLocalViewSize(_lastSampledTick, currentViewSize);
            }

            SetFrame(LanSession.LocalPlayerIndex, _lastSampledTick, localFrame);
            SendLocalInput(_lastSampledTick);
        }
    }

    private static void SendLocalViewSize(uint targetTick, LanViewSize viewSize)
    {
        Span<byte> span = stackalloc byte[LanPackets.TickViewSizeSize];
        int length = LanPackets.WriteTickViewSize(span, targetTick, (byte)LanSession.LocalPlayerIndex, viewSize);
        if (length > 0)
            SendPacketToPeers(span[..length]);
    }

    private static void SendLocalInput(uint targetTick)
    {
        int localPlayerIndex = LanSession.LocalPlayerIndex;
        InputFrame currentFrame = GetFrame(localPlayerIndex, targetTick);
        InputFrame previousFrame1 = targetTick > 0 ? GetFrame(localPlayerIndex, targetTick - 1) : default;
        InputFrame previousFrame2 = targetTick > 1 ? GetFrame(localPlayerIndex, targetTick - 2) : default;

        Span<byte> span = PacketBuffer;
        int length = LanPackets.WriteTickInput(
            span,
            targetTick,
            (byte)localPlayerIndex,
            currentFrame,
            previousFrame1,
            previousFrame2);

        if (length > 0)
            SendPacketToPeers(span[..length]);
    }

    private static void SendPacketToPeers(ReadOnlySpan<byte> data)
    {
        switch (LanSession.Role)
        {
            case LanRole.Client when LanSession.RemoteEndPoint is not null:
                LanTransport.SendTo(data, LanSession.RemoteEndPoint);
                break;
            case LanRole.Host:
                LanTransport.SendToConnectedClients(data);
                break;
        }
    }

    private static bool PollNetwork(Game game)
    {
        while (true)
        {
            Span<byte> span = ReceiveBuffer;
            int bytes = LanTransport.Receive(span, ref _pollEndPoint);
            if (bytes <= 0) break;

            if (!LanPackets.TryReadHeader(span[..bytes], out LanPacketType type))
                continue;

            switch (type)
            {
                case LanPacketType.Disconnect:
                    HandleDisconnectPacket(game);
                    return false;
                case LanPacketType.TickViewSize: HandleTickViewSizePacket(span[..bytes]); break;
                case LanPacketType.TickInput: HandleTickInputPacket(span[..bytes]); break;
                case LanPacketType.TickChecksum:
                    if (!HandleTickChecksumPacket(game, span[..bytes]))
                        return false;
                    break;
            }
        }

        return true;
    }

    private static void HandleDisconnectPacket(Game game)
    {
        if (LanSession.Role == LanRole.Host)
        {
            Span<byte> forward = stackalloc byte[LanPackets.HeaderSize];
            int length = LanPackets.WriteDisconnect(forward);
            if (length > 0)
                LanTransport.SendToConnectedClients(forward[..length], excludeEndPoint: _pollEndPoint);
        }

        AbortSession(game);
    }

    private static void HandleTickViewSizePacket(ReadOnlySpan<byte> packet)
    {
        if (!LanPackets.TryReadTickViewSize(
                packet,
                out uint tick,
                out byte playerIndex,
                out LanViewSize viewSize)) return;

        if (playerIndex >= LanSession.MaxPlayers || playerIndex == LanSession.LocalPlayerIndex) return;

        PendingViews.Schedule(playerIndex, tick, viewSize);

        if (LanSession.Role == LanRole.Host)
            LanTransport.SendToConnectedClients(packet, playerIndex);
    }

    private static void HandleTickInputPacket(ReadOnlySpan<byte> packet)
    {
        if (!LanPackets.TryReadTickInput(
                packet,
                out uint tick,
                out byte playerIndex,
                out InputFrame current,
                out InputFrame previous1,
                out InputFrame previous2)) return;

        if (playerIndex >= LanSession.MaxPlayers || playerIndex == LanSession.LocalPlayerIndex) return;

        SetFrame(playerIndex, tick, current);
        if (tick > 0)
            SetFrame(playerIndex, tick - 1, previous1);
        if (tick > 1)
            SetFrame(playerIndex, tick - 2, previous2);

        if (LanSession.Role == LanRole.Host)
            LanTransport.SendToConnectedClients(packet, playerIndex);
    }

    private static bool VerifyAndSendLocalChecksum(Game game, uint tick)
    {
        ulong localHash = LanStateChecksum.Compute(game);
        Checksums.RecordLocal(tick, localHash);
        SendLocalChecksum(tick, localHash);

        if (Checksums.VerifyLocalAgainstRemotes(game, tick, localHash)) return true;

        SendDisconnectAndAbort(game);
        return false;
    }

    private static void SendLocalChecksum(uint tick, ulong checksum)
    {
        Span<byte> span = stackalloc byte[LanPackets.TickChecksumSize];
        int length = LanPackets.WriteTickChecksum(span, tick, (byte)LanSession.LocalPlayerIndex, checksum);
        if (length > 0)
            SendPacketToPeers(span[..length]);
    }

    private static bool HandleTickChecksumPacket(Game game, ReadOnlySpan<byte> packet)
    {
        if (!LanPackets.TryReadTickChecksum(
                packet,
                out uint tick,
                out byte playerIndex,
                out ulong remoteHash)) return true;

        if (playerIndex >= LanSession.MaxPlayers || playerIndex == LanSession.LocalPlayerIndex) return true;
        if (tick == 0 || tick % ChecksumIntervalTicks != 0) return true;

        if (LanSession.Role == LanRole.Host)
            LanTransport.SendToConnectedClients(packet, playerIndex);

        if (Checksums.RecordRemoteAndVerify(game, tick, playerIndex, remoteHash)) return true;

        SendDisconnectAndAbort(game);
        return false;
    }

    private static void SendDisconnectPacket()
    {
        Span<byte> packet = stackalloc byte[LanPackets.HeaderSize];
        int length = LanPackets.WriteDisconnect(packet);
        if (length > 0)
            SendPacketToPeers(packet[..length]);
    }

    private static void ResetSessionState(Game game)
    {
        LanTransport.Close();
        Reset();
        game.Input.LockstepActive = false;
        LanSession.Reset();
    }

    private static void AbortSession(Game game)
    {
        ResetSessionState(game);
        DevMenu.InitialCategoryId = DevMenu.LanCategoryIndex;
        game.SetState(GameState.StopAll);
        game.ClearLevelDataAll();
        game.GoToDevMenu();
    }

    private static void SetFrame(int playerIndex, uint tick, InputFrame frame)
    {
        if ((uint)playerIndex >= LanSession.MaxPlayers) return;
        if (tick < _currentTick || tick - _currentTick >= BufferSize) return;

        int offset = playerIndex * BufferSize + (int)(tick & BufferMask);
        PlayerBuffers[offset] = frame;
        PlayerTick[offset] = tick;
    }

    private static InputFrame GetFrame(int playerIndex, uint tick)
    {
        if ((uint)playerIndex >= LanSession.MaxPlayers) return default;
        int offset = playerIndex * BufferSize + (int)(tick & BufferMask);
        return PlayerBuffers[offset];
    }

    private static bool HasInputs(uint tick)
    {
        var slot = (int)(tick & BufferMask);
        for (var p = 0; p < LanSession.MaxPlayers; p++)
            if (LanSession.IsSlotConnected(p) && PlayerTick[p * BufferSize + slot] != tick)
                return false;

        return true;
    }
}
