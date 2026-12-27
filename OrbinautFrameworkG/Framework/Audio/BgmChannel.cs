using Godot;

namespace Framework.Audio;

public struct BgmChannel
{
    public AudioStreamPlayer Player;
    public AudioStream? Stream;
    public BgmChannelState State;
    public float Volume;
    public float TargetVolume;
    public float FadeStep;
    public int RemainingTicks;
    public bool Paused;
}
