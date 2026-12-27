using Framework.Core;
using Framework.Fade;
using Framework.Input;

namespace Framework.Player;

/// <summary>
///     Manages input recording and playback for player ghost/replay and CPU following.
/// </summary>
public sealed class PlayerReplay
{
    private const int DefaultRecordLength = 32;
    private const int ReplayKeyCount = 9;

    private uint _pendingRecordPress;

    public RecordHistory RecordedData { get; } = new();
    public int RecordedDataLength { get; private set; }
    public int[][]? ReplayData { get; set; } = [];
    public int[] ReplayButtonTimer { get; } = new int[ReplayKeyCount];
    public int[] ReplayButtonState { get; } = new int[ReplayKeyCount];

    public void Reset(int playerIndex, int maxPlayers, int cpuDelay)
    {
        RecordedDataLength = playerIndex == 0
            ? maxPlayers * cpuDelay
            : DefaultRecordLength;
        RecordedData.Reset(RecordedDataLength);
        _pendingRecordPress = 0;

        for (var i = 0; i < ReplayKeyCount; i++)
        {
            ReplayButtonTimer[i] = -1;
            ReplayButtonState[i] = 0;
        }

        ReplayData = [];
    }

    public void UpdateInput(PlayerNode player)
    {
        int[][]? replayData = ReplayData;
        if (replayData is not null && replayData.Length > 0)
        {
            UpdateReplayInput(player, replayData);
            return;
        }

        if (player.InputLockControl) return;

        Game game = Game.Current;
        if (game.State == GameState.StopAll ||
            game.Fade.State != FadeState.None ||
            game.Fade.Direction != FadeDirection.None)
        {
            player.InputPress = default;
            player.InputDown = default;
            return;
        }

        if (player.PlayerIndex < InputSystem.SlotCount)
        {
            InputSystem input = game.Input;
            player.InputPress = input.CheckPressed(player.PlayerIndex);
            player.InputDown = input.Check(player.PlayerIndex);
        }
        else
        {
            player.InputPress = default;
            player.InputDown = default;
        }
    }

    public void RecordData(PlayerNode player, int insertPosition, InputFrame press)
    {
        if (insertPosition < 0 || insertPosition >= RecordedDataLength) return;

        PlayerNode.PlayerRecord record = CreateRecord(player, press);
        RecordedData.InsertAt(insertPosition, record);
    }

    public void FillRecords(PlayerNode player)
    {
        PlayerNode.PlayerRecord record = CreateRecord(player, player.InputPress);
        RecordedData.Fill(record);
    }

    public void RecordStepData(PlayerNode player)
    {
        _pendingRecordPress |= player.InputPress.Press;
        if (Game.Current is { AdvanceBaseStep: false }) return;

        PlayerNode.PlayerRecord record =
            CreateRecord(player, InputFrame.WithPress(player.InputPress, _pendingRecordPress));
        RecordedData.PushFront(record);
        _pendingRecordPress = 0;
    }

    private static PlayerNode.PlayerRecord CreateRecord(PlayerNode player, InputFrame press) => new(
        press,
        player.InputDown,
        (int)MathF.Floor(player.Position.X),
        (int)MathF.Floor(player.Position.Y),
        player.SetPushAnimationBy,
        player.Facing);

    private void UpdateReplayInput(PlayerNode player, int[][] replayData)
    {
        int limit = Math.Min(replayData.Length, InputFrame.ActionCount);
        uint press = player.InputPress.Press;
        uint down = player.InputDown.Down;

        for (var i = 0; i < limit; i++)
        {
            int[] timers = replayData[i];
            int total = timers.Length;

            var pressed = false;
            if (ReplayButtonState[i] < total)
            {
                if (Game.Current.AdvanceBaseStep)
                {
                    if (ReplayButtonTimer[i] < 0)
                        ReplayButtonTimer[i] = timers[0];

                    if (ReplayButtonTimer[i] > 0)
                    {
                        ReplayButtonTimer[i]--;
                    }
                    else
                    {
                        ReplayButtonState[i]++;
                        if (ReplayButtonState[i] < total)
                            ReplayButtonTimer[i] = timers[ReplayButtonState[i]];
                    }
                }

                pressed = ReplayButtonState[i] % 2 == 1;
            }

            uint bit = InputFrame.GetBit((InputAction)i);
            bool wasDown = (down & bit) != 0;
            if (pressed && !wasDown)
                press |= bit;
            else
                press &= ~bit;

            if (pressed)
                down |= bit;
            else
                down &= ~bit;
        }

        player.InputPress = InputFrame.WithPress(player.InputPress, press);
        player.InputDown = InputFrame.WithDown(player.InputDown, down);
    }

    /// <summary>
    ///     Fixed-capacity ring buffer storing recent player state records with index 0 as most recent.
    /// </summary>
    public sealed class RecordHistory
    {
        private PlayerNode.PlayerRecord[] _buffer = [];
        private int _capacity;
        private int _head;

        public int Count { get; private set; }

        public PlayerNode.PlayerRecord this[int index] => (uint)index >= (uint)Count
            ? throw new ArgumentOutOfRangeException(nameof(index))
            : _buffer[(_head + index) % _capacity];

        public void Reset(int capacity)
        {
            _capacity = capacity;
            if (_buffer.Length < capacity)
                _buffer = new PlayerNode.PlayerRecord[capacity];
            _head = 0;
            Count = 0;
        }

        public void PushFront(in PlayerNode.PlayerRecord record)
        {
            if (_capacity <= 0) return;

            _head = (_head - 1 + _capacity) % _capacity;
            _buffer[_head] = record;
            if (Count < _capacity)
                Count++;
        }

        public void Fill(in PlayerNode.PlayerRecord record)
        {
            if (_capacity <= 0) return;

            _head = 0;
            Count = _capacity;
            Array.Fill(_buffer, record, 0, _capacity);
        }

        public void InsertAt(int insertPosition, in PlayerNode.PlayerRecord record)
        {
            if (insertPosition < 0 || insertPosition >= _capacity) return;

            if (insertPosition == 0)
            {
                PushFront(record);
                return;
            }

            if (insertPosition >= Count)
            {
                _buffer[(_head + Count) % _capacity] = record;
                Count++;
                return;
            }

            int newCount = Math.Min(Count + 1, _capacity);
            for (int i = newCount - 1; i > insertPosition; i--)
                _buffer[(_head + i) % _capacity] = _buffer[(_head + i - 1) % _capacity];

            _buffer[(_head + insertPosition) % _capacity] = record;
            Count = newCount;
        }
    }
}
