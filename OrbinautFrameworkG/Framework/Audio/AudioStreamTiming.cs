using Godot;

namespace Framework.Audio;

/// <summary>
///     Computes deterministic base-tick playback durations for audio streams.
/// </summary>
public static class AudioStreamTiming
{
    private const int InfiniteTicks = -1;
    private const double BaseTicksPerSecond = Game.GameSpeedDefault;
    private const double TickRoundingEpsilon = 1e-6;

    /// <summary>
    ///     Calculates the number of base simulation ticks before a stream finishes playing,
    ///     or <see cref="InfiniteTicks" /> if the stream loops.
    /// </summary>
    /// <param name="stream">The audio stream to measure.</param>
    /// <param name="pitchScale">The playback pitch multiplier applied to the stream.</param>
    /// <returns>The tick duration including the active start tick, or <see cref="InfiniteTicks" />.</returns>
    public static int ComputeDurationTicks(AudioStream stream, float pitchScale = 1f)
    {
        if (IsLooping(stream)) return InfiniteTicks;

        double lengthSeconds = stream.GetLength();
        if (lengthSeconds <= 0.0) return 1;

        double effectivePitch = pitchScale > 0f ? pitchScale : 1.0;
        var ticks = (int)Math.Ceiling(lengthSeconds / effectivePitch * BaseTicksPerSecond - TickRoundingEpsilon);
        return Math.Max(1, ticks) + 1;
    }

    /// <summary>
    ///     Determines whether the specified audio stream is configured to loop.
    /// </summary>
    /// <param name="stream">The audio stream to inspect.</param>
    /// <returns><see langword="true" /> if the stream loops; otherwise, <see langword="false" />.</returns>
    public static bool IsLooping(AudioStream stream) => stream switch
    {
        AudioStreamWav wav => wav.LoopMode != AudioStreamWav.LoopModeEnum.Disabled,
        AudioStreamOggVorbis ogg => ogg.Loop,
        AudioStreamMP3 mp3 => mp3.Loop,
        _ => false
    };
}
