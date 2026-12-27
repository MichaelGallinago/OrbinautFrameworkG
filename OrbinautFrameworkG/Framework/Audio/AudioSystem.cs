using Framework.Save;
using Framework.Utilities;
using Godot;

namespace Framework.Audio;

public sealed partial class AudioSystem : Node
{
    private static readonly StringName MusicBus = "Music";
    private static readonly StringName SfxBus = "SFX";
    private static readonly StringName JingleBus = "Jingle";

    private readonly AudioBgmManager _bgm = new();
    private readonly AudioSfxManager _sfx = new();

    private bool _initialized;
    private int _jingleBusIndex = -1;
    private int _musicBusIndex = -1;
    private int _sfxBusIndex = -1;

    [Export] private AudioStreamPlayer[] _bgmPlayers = [];
    [Export] private AudioStreamPlayer _jinglePlayer = null!;
    [Export] private AudioStreamPlayer[] _sfxPlayers = [];

    [Export]
    public float MusicVolume
    {
        get;
        set
        {
            if (field.IsExactlyEqual(value)) return;
            field = value;
            ApplyBusVolumes();
        }
    } = Settings.MusicVolume;

    [Export]
    public float SfxVolume
    {
        get;
        set
        {
            if (field.IsExactlyEqual(value)) return;
            field = value;
            ApplyBusVolumes();
        }
    } = Settings.SfxVolume;

    public override void _EnterTree()
    {
        Game.Current.RegisterAudio(this);
        EnsureInitialized();
    }

    public override void _ExitTree()
    {
        if (_initialized)
        {
            _bgm.Shutdown();
            _sfx.Shutdown();
            _initialized = false;
        }

        if (Game.HasCurrent)
            Game.Current.UnregisterAudio(this);
    }

    public override void _Ready() => EnsureInitialized();

    /// <summary>
    ///     Plays a jingle on the dedicated jingle channel, ducking regular BGM channels.
    /// </summary>
    /// <param name="stream">The jingle audio stream.</param>
    /// <returns>The stream instance if started, or null.</returns>
    public AudioStream? PlayJingle(AudioStream? stream)
    {
        EnsureInitialized();
        return _bgm.PlayJingle(stream);
    }

    /// <summary>
    ///     Stops the jingle channel, fading out the volume over a duration.
    /// </summary>
    /// <param name="fadeMultiplier">
    ///     Fade-out time multiplier, where 1 corresponds to a normal duration of 0.5 seconds.
    /// </param>
    public void StopJingle(float fadeMultiplier = 0f) => _bgm.StopJingle(fadeMultiplier);

    public bool IsJinglePlaying() => _bgm.IsJinglePlaying();

    /// <summary>
    ///     Plays BGM on the specified channel if not already playing.
    /// </summary>
    /// <param name="stream">The sound stream to play.</param>
    /// <param name="channel">The channel index (default is 0).</param>
    /// <returns>The stream instance if started, or null.</returns>
    public AudioStream? PlayBgm(AudioStream? stream, int channel = 0)
    {
        EnsureInitialized();
        return _bgm.Play(stream, channel);
    }

    /// <summary>
    ///     Stops BGM on the specified channel, fading out the volume over a duration.
    /// </summary>
    /// <param name="fadeMultiplier">
    ///     Fade-out time multiplier, where 1 corresponds to a normal duration of 0.5 seconds.
    /// </param>
    /// <param name="channel">The channel index (default is 0).</param>
    public void StopBgm(float fadeMultiplier, int channel = 0) => _bgm.Stop(fadeMultiplier, channel);

    /// <summary>
    ///     Mutes BGM on the specified channel, fading out the volume over a duration.
    /// </summary>
    /// <param name="fadeMultiplier">
    ///     Fade-out time multiplier, where 1 corresponds to a normal duration of 0.5 seconds.
    /// </param>
    /// <param name="channel">The channel index (default is 0).</param>
    public void MuteBgm(float fadeMultiplier, int channel = 0) => _bgm.Mute(fadeMultiplier, channel);

    /// <summary>
    ///     Unmutes BGM on the specified channel, gradually fading in the volume.
    /// </summary>
    /// <param name="fadeMultiplier">
    ///     Fade-in time multiplier,
    ///     where 1 corresponds to a normal duration of 0.5 seconds.
    /// </param>
    /// <param name="channel">The channel index (default is 0).</param>
    public void UnmuteBgm(float fadeMultiplier, int channel = 0) => _bgm.Unmute(fadeMultiplier, channel);

    public bool IsBgmPlaying(int channel = 0) => _bgm.IsPlaying(channel);

    /// <summary>
    ///     Plays a sound effect, stopping any current instance of the same sound asset.
    /// </summary>
    /// <param name="stream">The sound stream to play.</param>
    public void PlaySfx(AudioStream stream)
    {
        EnsureInitialized();
        _sfx.Play(stream);
    }

    /// <summary>
    ///     Plays a sound effect with a custom pitch scale.
    /// </summary>
    public void PlaySfx(AudioStream stream, float pitchScale)
    {
        EnsureInitialized();
        _sfx.Play(stream, pitchScale);
    }

    /// <summary>
    ///     Pre-assigns an audio stream to an idle stream player to avoid first-play initialisation latency.
    /// </summary>
    public void WarmupSfx(AudioStream? stream)
    {
        EnsureInitialized();
        _sfx.Warmup(stream);
    }

    public void StopSfx(AudioStream stream) => _sfx.Stop(stream);

    public bool IsSfxPlaying(AudioStream stream) => _sfx.IsPlaying(stream);

    /// <summary>
    ///     Plays alternating ring sound effect.
    /// </summary>
    public void PlayRing(AudioStream ringRight, AudioStream ringLeft)
    {
        EnsureInitialized();
        _sfx.PlayRing(ringRight, ringLeft);
    }

    public void StopAll()
    {
        _bgm.StopAll();
        _sfx.StopAll();
    }

    public BgmChannelState GetBgmChannelState(int channel) => _bgm.GetChannelState(channel);

    public float GetBgmChannelVolume(int channel) => _bgm.GetChannelVolume(channel);

    public AudioStream? GetBgmChannelStream(int channel) => _bgm.GetChannelStream(channel);

    public AudioStreamPlayer GetBgmChannelPlayer(int channel) => _bgm.GetChannelPlayer(channel);

    public void PauseAll()
    {
        _bgm.PauseAll();
        _sfx.PauseAll();
    }

    public void ResumeAll()
    {
        _bgm.ResumeAll();
        _sfx.ResumeAll();
    }

    public void Update()
    {
        _bgm.Update();
        _sfx.Update();
    }

    private void EnsureInitialized()
    {
        if (_initialized) return;
        _initialized = true;

        _musicBusIndex = AudioServer.GetBusIndex(MusicBus);
        _sfxBusIndex = AudioServer.GetBusIndex(SfxBus);
        _jingleBusIndex = AudioServer.GetBusIndex(JingleBus);

        ApplyBusVolumes();
        _bgm.Initialize(_bgmPlayers, _jinglePlayer);
        _sfx.Initialize(_sfxPlayers);
    }

    private void ApplyBusVolumes()
    {
        if (_musicBusIndex < 0 || _sfxBusIndex < 0 || _jingleBusIndex < 0) return;

        bool musicMuted = MusicVolume <= 0f;
        bool sfxMuted = SfxVolume <= 0f;
        float musicDecibels = MathG.PerceptualVolumeToDecibels(MusicVolume);
        float sfxDecibels = MathG.PerceptualVolumeToDecibels(SfxVolume);

        AudioServer.SetBusMute(_musicBusIndex, musicMuted);
        AudioServer.SetBusMute(_sfxBusIndex, sfxMuted);
        AudioServer.SetBusMute(_jingleBusIndex, musicMuted);
        AudioServer.SetBusVolumeDb(_musicBusIndex, musicDecibels);
        AudioServer.SetBusVolumeDb(_sfxBusIndex, sfxDecibels);
        AudioServer.SetBusVolumeDb(_jingleBusIndex, musicDecibels);
    }
}
