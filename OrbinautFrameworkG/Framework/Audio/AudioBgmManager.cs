using Framework.Utilities;
using Godot;

namespace Framework.Audio;

/// <summary>
///     Manages background music channels, cross-fades, and jingle ducking.
/// </summary>
public sealed class AudioBgmManager
{
    private const float FadeSecondsMultiplier = 0.5f;
    private const float TicksPerSecond = 60f;

    private BgmChannel[] _channels = [];
    private int _jingleChannel = -1;

    /// <summary>
    ///     Configures the BGM manager with the audio stream players for standard BGM and optional jingle channels.
    /// </summary>
    /// <param name="bgmPlayers">The audio stream players for standard BGM channels.</param>
    /// <param name="jinglePlayer">The optional audio stream player for the jingle channel.</param>
    public void Initialize(AudioStreamPlayer[] bgmPlayers, AudioStreamPlayer? jinglePlayer = null)
    {
        Shutdown();

        int totalChannels = bgmPlayers.Length + (jinglePlayer is not null ? 1 : 0);
        _channels = new BgmChannel[totalChannels];
        _jingleChannel = jinglePlayer is not null ? totalChannels - 1 : -1;

        for (var i = 0; i < bgmPlayers.Length; i++)
            RegisterBgmChannel(i, bgmPlayers[i]);

        if (jinglePlayer is not null)
            RegisterBgmChannel(_jingleChannel, jinglePlayer);
    }

    public void Shutdown()
    {
        _channels = [];
        _jingleChannel = -1;
    }

    /// <summary>
    ///     Plays BGM on the specified channel if not already playing.
    /// </summary>
    /// <param name="stream">The sound stream to play.</param>
    /// <param name="channel">The channel index (default is 0).</param>
    /// <returns>The stream instance if started, or null.</returns>
    public AudioStream? Play(AudioStream? stream, int channel = 0)
    {
        if (channel < 0 || channel >= _channels.Length) return null;

        BgmChannel bgmChannel = _channels[channel];
        AudioStream? current = bgmChannel.Stream;

        if (stream is null)
        {
            if (current is not null)
                ClearChannel(channel);
            return null;
        }

        if (bgmChannel.State == BgmChannelState.Stop)
        {
            bool jinglePlaying = _jingleChannel >= 0 && _channels[_jingleChannel].Stream is not null;
            bgmChannel.State = jinglePlaying
                ? BgmChannelState.TemporaryMute
                : BgmChannelState.Default;
        }

        if (current is not null)
        {
            bgmChannel.Player.Stop();
            bgmChannel.Stream = null;
        }

        SetStreamToBgmChannel(channel, stream, ref bgmChannel);

        return stream;
    }

    /// <summary>
    ///     Plays a jingle on the dedicated jingle channel, ducking regular BGM channels.
    /// </summary>
    /// <param name="stream">The jingle audio stream.</param>
    /// <returns>The stream instance if started, or null.</returns>
    public AudioStream? PlayJingle(AudioStream? stream) =>
        _jingleChannel >= 0 ? Play(stream, _jingleChannel) : null;

    /// <summary>
    ///     Stops the jingle channel, fading out the volume over a duration.
    /// </summary>
    /// <param name="fadeMultiplier">
    ///     Fade-out time multiplier, where 1 corresponds to a normal duration of 0.5 seconds.
    /// </param>
    public void StopJingle(float fadeMultiplier = 0f)
    {
        if (_jingleChannel >= 0)
            Stop(fadeMultiplier, _jingleChannel);
    }

    public bool IsJinglePlaying() => _jingleChannel >= 0 && IsPlaying(_jingleChannel);

    /// <summary>
    ///     Stops BGM on the specified channel, fading out the volume over a duration.
    /// </summary>
    /// <param name="fadeMultiplier">
    ///     Fade-out time multiplier, where 1 corresponds to a normal duration of 0.5 seconds.
    /// </param>
    /// <param name="channel">The channel index (default is 0).</param>
    public void Stop(float fadeMultiplier, int channel = 0)
    {
        if (channel < 0 || channel >= _channels.Length) return;

        BgmChannel bgmChannel = _channels[channel];
        if (bgmChannel.Stream is null) return;

        bgmChannel.State = BgmChannelState.Stop;
        _channels[channel] = bgmChannel;
        StartChannelFade(channel, 0f, fadeMultiplier);
    }

    /// <summary>
    ///     Mutes BGM on the specified channel, fading out the volume over a duration.
    /// </summary>
    /// <param name="fadeMultiplier">
    ///     Fade-out time multiplier, where 1 corresponds to a normal duration of 0.5 seconds.
    /// </param>
    /// <param name="channel">The channel index (default is 0).</param>
    public void Mute(float fadeMultiplier, int channel = 0)
    {
        if (channel < 0 || channel >= _channels.Length) return;

        BgmChannel bgmChannel = _channels[channel];
        if (bgmChannel.Stream is null) return;

        if (bgmChannel.State != BgmChannelState.TemporaryMute)
        {
            bgmChannel.State = BgmChannelState.Mute;
            _channels[channel] = bgmChannel;
        }

        StartChannelFade(channel, 0f, fadeMultiplier);
    }

    /// <summary>
    ///     Unmutes BGM on the specified channel, gradually fading in the volume.
    /// </summary>
    /// <param name="fadeMultiplier">
    ///     Fade-in time multiplier, where 1 corresponds to a normal duration of 0.5 seconds.
    /// </param>
    /// <param name="channel">The channel index (default is 0).</param>
    public void Unmute(float fadeMultiplier, int channel = 0)
    {
        if (channel < 0 || channel >= _channels.Length) return;

        BgmChannel bgmChannel = _channels[channel];
        if (bgmChannel.Stream is null) return;

        bgmChannel.State = BgmChannelState.Default;
        _channels[channel] = bgmChannel;
        StartChannelFade(channel, 1f, fadeMultiplier);
    }

    public bool IsPlaying(int channel = 0) =>
        channel >= 0 && channel < _channels.Length &&
        _channels[channel].Stream is not null;

    public void StopAll()
    {
        for (var i = 0; i < _channels.Length; i++)
        {
            if (_channels[i].Stream is null) continue;
            ClearChannel(i);
        }
    }

    public void PauseAll()
    {
        for (var i = 0; i < _channels.Length; i++)
        {
            ref BgmChannel channel = ref _channels[i];
            if (channel.Stream is null) continue;

            channel.Paused = true;
            if (channel.Player.Playing)
                channel.Player.StreamPaused = true;
        }
    }

    public void ResumeAll()
    {
        for (var i = 0; i < _channels.Length; i++)
        {
            ref BgmChannel channel = ref _channels[i];
            if (!channel.Paused && !channel.Player.StreamPaused) continue;

            channel.Paused = false;
            if (channel.Player.StreamPaused)
                channel.Player.StreamPaused = false;
        }
    }

    public BgmChannelState GetChannelState(int channel) => _channels[channel].State;

    public float GetChannelVolume(int channel) => _channels[channel].Volume;

    public AudioStream? GetChannelStream(int channel) => _channels[channel].Stream;

    public AudioStreamPlayer GetChannelPlayer(int channel) => _channels[channel].Player;

    /// <summary>
    ///     Updates active BGM channels, handling volume fades and jingle ducking.
    /// </summary>
    public void Update()
    {
        if (_channels.Length == 0) return;

        AudioStream? jingleStream = _jingleChannel >= 0 ? _channels[_jingleChannel].Stream : null;

        for (var i = 0; i < _channels.Length; i++)
            UpdateChannel(i, jingleStream);
    }

    private void UpdateChannel(int index, AudioStream? jingleStream)
    {
        ref BgmChannel channel = ref _channels[index];
        if (channel.Stream is null || channel.Paused) return;

        UpdateChannelFade(ref channel);

        if (TryClearStoppedChannel(index, in channel)) return;

        if (channel.RemainingTicks > 0 && --channel.RemainingTicks == 0)
        {
            ClearChannel(index);
            return;
        }

        if (index == _jingleChannel) return;

        UpdateJingleDucking(index, ref channel, jingleStream);
    }

    private static void UpdateChannelFade(ref BgmChannel channel)
    {
        if (channel.FadeStep <= 0f || channel.Volume.IsExactlyEqual(channel.TargetVolume)) return;

        channel.Volume = MathG.MoveTowardChecked(
            channel.Volume, channel.TargetVolume, channel.FadeStep, out bool isFinished);

        if (isFinished)
            channel.FadeStep = 0f;

        channel.Player.VolumeDb = MathG.ToDecibels(channel.Volume);
    }

    private bool TryClearStoppedChannel(int index, in BgmChannel channel)
    {
        if (channel is not { State: BgmChannelState.Stop, Volume: <= 0f }) return false;

        ClearChannel(index);
        return true;
    }

    private void UpdateJingleDucking(int index, ref BgmChannel channel, AudioStream? jingleStream)
    {
        if (jingleStream is not null)
        {
            if (channel.State != BgmChannelState.Mute)
                channel.State = BgmChannelState.TemporaryMute;

            Mute(0f, index);
        }
        else if (channel.State == BgmChannelState.TemporaryMute)
        {
            Unmute(1f, index);
        }
    }

    private void StartChannelFade(int channel, float targetVolume, float fadeMultiplier)
    {
        BgmChannel bgmChannel = _channels[channel];

        float durationTicks = fadeMultiplier * FadeSecondsMultiplier * TicksPerSecond;
        bgmChannel.TargetVolume = targetVolume;
        bgmChannel.FadeStep = durationTicks <= 0f
            ? 1f
            : Math.Abs(targetVolume - bgmChannel.Volume) / durationTicks;

        _channels[channel] = bgmChannel;
    }

    private void ClearChannel(int channel)
    {
        BgmChannel bgmChannel = _channels[channel];

        bgmChannel.Player.Stop();
        bgmChannel.Player.StreamPaused = false;
        bgmChannel.Player.Stream = null;
        bgmChannel.Stream = null;
        bgmChannel.State = BgmChannelState.Default;
        bgmChannel.Volume = 1f;
        bgmChannel.TargetVolume = 1f;
        bgmChannel.FadeStep = 0f;
        bgmChannel.RemainingTicks = 0;
        bgmChannel.Paused = false;
        bgmChannel.Player.VolumeDb = 0f;

        _channels[channel] = bgmChannel;
    }

    private void SetStreamToBgmChannel(int channel, AudioStream stream, ref BgmChannel bgmChannel)
    {
        float gain = bgmChannel.State == BgmChannelState.TemporaryMute ? 0f : 1f;
        bgmChannel.Volume = gain;
        bgmChannel.TargetVolume = gain;
        bgmChannel.FadeStep = 0f;
        bgmChannel.RemainingTicks = AudioStreamTiming.ComputeDurationTicks(stream);
        bgmChannel.Paused = false;
        bgmChannel.Player.VolumeDb = MathG.ToDecibels(gain);

        bgmChannel.Player.Stream = stream;
        bgmChannel.Player.StreamPaused = false;
        bgmChannel.Player.Play();
        bgmChannel.Stream = stream;
        _channels[channel] = bgmChannel;
    }

    private void RegisterBgmChannel(int channelIndex, AudioStreamPlayer player)
    {
        _channels[channelIndex] = new BgmChannel
        {
            Player = player,
            State = BgmChannelState.Default,
            Volume = 1f,
            TargetVolume = 1f
        };
    }
}
