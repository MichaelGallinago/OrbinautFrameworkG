namespace Framework.Network;

public sealed class LanChecksumTracker
{
    private const int HistorySize = 64;
    private const int HistoryMask = HistorySize - 1;

    private readonly ulong[] _localHashes = new ulong[HistorySize];
    private readonly uint[] _localTicks = new uint[HistorySize];
    private readonly ulong[] _remoteHashes = new ulong[LanSession.MaxPlayers * HistorySize];
    private readonly uint[] _remoteTicks = new uint[LanSession.MaxPlayers * HistorySize];

    public void Clear()
    {
        Array.Fill(_localTicks, uint.MaxValue);
        Array.Clear(_localHashes);
        Array.Fill(_remoteTicks, uint.MaxValue);
        Array.Clear(_remoteHashes);
    }

    public void RecordLocal(uint tick, ulong localHash)
    {
        int slot = GetSlot(tick);
        _localTicks[slot] = tick;
        _localHashes[slot] = localHash;
    }

    public bool VerifyLocalAgainstRemotes(Game game, uint tick, ulong localChecksum)
    {
        int slot = GetSlot(tick);
        for (var playerIndex = 0; playerIndex < LanSession.MaxPlayers; playerIndex++)
        {
            if (playerIndex == LanSession.LocalPlayerIndex || !LanSession.IsSlotConnected(playerIndex)) continue;

            int remoteOffset = playerIndex * HistorySize + slot;
            if (_remoteTicks[remoteOffset] != tick) continue;

            ulong remoteChecksum = _remoteHashes[remoteOffset];
            if (remoteChecksum == localChecksum) continue;

#if TOOLS
            LanStateChecksum.LogDesyncDiagnostics(game, tick, playerIndex, localChecksum, remoteChecksum);
#else
            _ = game;
#endif
            return false;
        }

        return true;
    }

    public bool RecordRemoteAndVerify(Game game, uint tick, byte playerIndex, ulong remoteChecksum)
    {
        int slot = GetSlot(tick);
        int remoteOffset = playerIndex * HistorySize + slot;
        _remoteTicks[remoteOffset] = tick;
        _remoteHashes[remoteOffset] = remoteChecksum;

        if (_localTicks[slot] != tick) return true;

        ulong localChecksum = _localHashes[slot];
        if (localChecksum == remoteChecksum) return true;

#if TOOLS
        LanStateChecksum.LogDesyncDiagnostics(game, tick, playerIndex, localChecksum, remoteChecksum);
#else
        _ = game;
#endif
        return false;
    }

    private static int GetSlot(uint tick) => (int)((tick / LanLockstep.ChecksumIntervalTicks) & HistoryMask);
}
