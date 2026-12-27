namespace Framework.Network;

/// <summary>
///     Queues tick-synchronised view-size changes per player slot for deterministic lockstep application.
/// </summary>
public sealed class LanPendingViewQueue
{
    private const int Capacity = 64;

    private readonly PendingViewChange[] _changes = new PendingViewChange[LanSession.MaxPlayers * Capacity];
    private readonly int[] _counts = new int[LanSession.MaxPlayers];

    public void Clear()
    {
        Array.Clear(_counts);
        Array.Clear(_changes);
    }

    public void Schedule(int playerIndex, uint tick, LanViewSize viewSize)
    {
        if ((uint)playerIndex >= LanSession.MaxPlayers) return;

        LanViewSize sanitized = LanSession.SanitizeViewSize(viewSize);
        int baseOffset = playerIndex * Capacity;
        int count = _counts[playerIndex];

        for (var i = 0; i < count; i++)
        {
            if (_changes[baseOffset + i].Tick != tick) continue;
            _changes[baseOffset + i].ViewSize = sanitized;
            return;
        }

        if (count >= Capacity)
        {
            for (var i = 1; i < count; i++)
                _changes[baseOffset + i - 1] = _changes[baseOffset + i];
            count--;
        }

        int insertIndex = count;
        while (insertIndex > 0 && _changes[baseOffset + insertIndex - 1].Tick > tick)
        {
            _changes[baseOffset + insertIndex] = _changes[baseOffset + insertIndex - 1];
            insertIndex--;
        }

        _changes[baseOffset + insertIndex] = new PendingViewChange { Tick = tick, ViewSize = sanitized };
        _counts[playerIndex] = count + 1;
    }

    public bool TryDequeueReady(int playerIndex, uint tick, out LanViewSize viewSize)
    {
        viewSize = default;
        if ((uint)playerIndex >= LanSession.MaxPlayers) return false;

        int count = _counts[playerIndex];
        if (count == 0) return false;

        int baseOffset = playerIndex * Capacity;
        var consumed = 0;
        while (consumed < count && _changes[baseOffset + consumed].Tick <= tick)
        {
            viewSize = _changes[baseOffset + consumed].ViewSize;
            consumed++;
        }

        if (consumed == 0) return false;

        int remaining = count - consumed;
        for (var i = 0; i < remaining; i++)
            _changes[baseOffset + i] = _changes[baseOffset + consumed + i];
        _counts[playerIndex] = remaining;
        return true;
    }

    private struct PendingViewChange
    {
        public uint Tick;
        public LanViewSize ViewSize;
    }
}
