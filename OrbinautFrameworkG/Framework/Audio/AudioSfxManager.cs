using Framework.Utilities;
using Godot;

namespace Framework.Audio;

/// <summary>
///     Manages the sound effects player pool, LRU stealing, deterministic tick expiration, and ring sound alternation.
/// </summary>
public sealed class AudioSfxManager
{
    private readonly Dictionary<AudioStream, int> _activeSfx = new();
    private readonly List<int> _freeSfx = [];
    private readonly List<int> _sfxOrder = [];

    private int _ringSoundCounter;
    private SfxSlot[] _slots = [];

    /// <summary>
    ///     Configures the SFX manager with the audio stream players to use for sound effects.
    /// </summary>
    /// <param name="players">The audio stream players to use for sound effects.</param>
    public void Initialize(AudioStreamPlayer[] players)
    {
        Shutdown();

        _slots = new SfxSlot[players.Length];
        _activeSfx.Clear();
        _freeSfx.Clear();
        _sfxOrder.Clear();

        _activeSfx.EnsureCapacity(players.Length);
        _freeSfx.EnsureCapacity(players.Length);
        _sfxOrder.EnsureCapacity(players.Length);

        for (var i = 0; i < players.Length; i++)
        {
            _slots[i] = new SfxSlot { Player = players[i] };
            _freeSfx.Add(i);
        }
    }

    public void Shutdown()
    {
        _slots = [];
        _activeSfx.Clear();
        _freeSfx.Clear();
        _sfxOrder.Clear();
    }

    /// <summary>
    ///     Pre-assigns an audio stream to an idle stream player to avoid first-play initialisation latency.
    /// </summary>
    /// <param name="stream">The sound stream to warm up.</param>
    public void Warmup(AudioStream? stream)
    {
        if (stream is null || _slots.Length == 0) return;
        if (_activeSfx.ContainsKey(stream)) return;
        if (_freeSfx.Count == 0) return;

        foreach (int sfx in _freeSfx)
            if (ReferenceEquals(_slots[sfx].Player.Stream, stream))
                return;

        int slotIndex = _freeSfx[0];
        _freeSfx.RemoveAt(0);
        _slots[slotIndex].Player.Stream = stream;
        _freeSfx.Add(slotIndex);
    }

    /// <summary>
    ///     Plays a sound effect, restarting it if it is already active.
    /// </summary>
    /// <param name="stream">The sound stream to play.</param>
    public void Play(AudioStream stream) => Play(stream, 1f);

    /// <summary>
    ///     Plays a sound effect with a custom pitch scale, restarting it if it is already active.
    /// </summary>
    /// <param name="stream">The sound stream to play.</param>
    /// <param name="pitchScale">The pitch scale to apply.</param>
    public void Play(AudioStream stream, float pitchScale)
    {
        if (_slots.Length == 0) return;

        int durationTicks = AudioStreamTiming.ComputeDurationTicks(stream, pitchScale);

        if (_activeSfx.TryGetValue(stream, out int slotIndex))
        {
            ref SfxSlot activeSlot = ref _slots[slotIndex];
            if (!activeSlot.Player.PitchScale.IsExactlyEqual(pitchScale))
                activeSlot.Player.PitchScale = pitchScale;

            if (activeSlot.Player.StreamPaused)
                activeSlot.Player.StreamPaused = false;

            activeSlot.Paused = false;
            activeSlot.RemainingTicks = durationTicks;
            activeSlot.Player.Play();
            return;
        }

        slotIndex = AcquireSfxSlot(stream);
        ref SfxSlot slot = ref _slots[slotIndex];
        if (!ReferenceEquals(slot.Player.Stream, stream))
            slot.Player.Stream = stream;

        slot.Stream = stream;
        slot.RemainingTicks = durationTicks;
        slot.Paused = false;
        _activeSfx.Add(stream, slotIndex);
        _sfxOrder.Add(slotIndex);

        if (!slot.Player.PitchScale.IsExactlyEqual(pitchScale))
            slot.Player.PitchScale = pitchScale;

        if (slot.Player.StreamPaused)
            slot.Player.StreamPaused = false;

        slot.Player.Play();
    }

    public void Stop(AudioStream stream)
    {
        if (!_activeSfx.TryGetValue(stream, out int slotIndex)) return;

        AudioStreamPlayer player = _slots[slotIndex].Player;
        player.Stop();
        if (!player.PitchScale.IsExactlyEqual(1f))
            player.PitchScale = 1f;

        ReleaseSfxSlot(slotIndex);
    }

    public bool IsPlaying(AudioStream stream) => _activeSfx.ContainsKey(stream);

    /// <summary>
    ///     Plays alternating ring sound effects between left and right channels.
    /// </summary>
    /// <param name="ringRight">The right channel ring sound stream.</param>
    /// <param name="ringLeft">The left channel ring sound stream.</param>
    public void PlayRing(AudioStream ringRight, AudioStream ringLeft) =>
        Play((_ringSoundCounter++ & 1) == 0 ? ringRight : ringLeft);

    /// <summary>
    ///     Advances deterministic playback timers for active sound effects and releases expired slots.
    /// </summary>
    public void Update()
    {
        for (int i = _sfxOrder.Count - 1; i >= 0; i--)
        {
            int slotIndex = _sfxOrder[i];
            ref SfxSlot slot = ref _slots[slotIndex];
            if (slot.Paused || slot.RemainingTicks < 0) continue;
            if (--slot.RemainingTicks > 0) continue;

            ReleaseSfxSlot(slotIndex);
        }
    }

    public void StopAll()
    {
        for (var i = 0; i < _slots.Length; i++)
        {
            AudioStreamPlayer player = _slots[i].Player;
            player.Stop();
            player.StreamPaused = false;
            if (!player.PitchScale.IsExactlyEqual(1f))
                player.PitchScale = 1f;

            if (EvictSfxSlot(i))
                _freeSfx.Add(i);
        }
    }

    public void PauseAll()
    {
        for (var i = 0; i < _slots.Length; i++)
        {
            ref SfxSlot slot = ref _slots[i];
            if (slot.Stream is not null)
                slot.Paused = true;

            if (slot.Player.Playing)
                slot.Player.StreamPaused = true;
        }
    }

    public void ResumeAll()
    {
        for (var i = 0; i < _slots.Length; i++)
        {
            ref SfxSlot slot = ref _slots[i];
            slot.Paused = false;

            if (slot.Player.StreamPaused)
                slot.Player.StreamPaused = false;
        }
    }

    private int AcquireSfxSlot(AudioStream stream)
    {
        for (int i = _freeSfx.Count - 1; i >= 0; i--)
        {
            int candidateIndex = _freeSfx[i];
            if (!ReferenceEquals(_slots[candidateIndex].Player.Stream, stream)) continue;

            _freeSfx.RemoveAt(i);
            return candidateIndex;
        }

        if (_freeSfx.Count > 0)
        {
            int freeIndex = _freeSfx[0];
            _freeSfx.RemoveAt(0);
            return freeIndex;
        }

        int stolenIndex = _sfxOrder[0];
        AudioStreamPlayer stolenPlayer = _slots[stolenIndex].Player;
        stolenPlayer.Stop();
        if (!stolenPlayer.PitchScale.IsExactlyEqual(1f))
            stolenPlayer.PitchScale = 1f;
        EvictSfxSlot(stolenIndex);

        return stolenIndex;
    }

    private void ReleaseSfxSlot(int slotIndex)
    {
        if (!EvictSfxSlot(slotIndex)) return;
        _freeSfx.Add(slotIndex);
    }

    private bool EvictSfxSlot(int slotIndex)
    {
        ref SfxSlot slot = ref _slots[slotIndex];
        AudioStream? key = slot.Stream;
        if (key is null) return false;

        slot.Stream = null;
        slot.RemainingTicks = 0;
        slot.Paused = false;
        _activeSfx.Remove(key);
        _sfxOrder.Remove(slotIndex);
        if (slot.Player.StreamPaused)
            slot.Player.StreamPaused = false;

        return true;
    }

    private struct SfxSlot
    {
        public AudioStreamPlayer Player;
        public AudioStream? Stream;
        public int RemainingTicks;
        public bool Paused;
    }
}
