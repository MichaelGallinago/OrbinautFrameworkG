using Godot;

namespace Framework.Player;

public sealed partial class PlayerSoundData : Resource
{
    [Export] public AudioStream Alert { get; set; } = null!;
    [Export] public AudioStream BgmDrowning { get; set; } = null!;
    [Export] public AudioStream BgmHighSpeed { get; set; } = null!;
    [Export] public AudioStream BgmInvincibility { get; set; } = null!;
    [Export] public AudioStream DashCharge { get; set; } = null!;
    [Export] public AudioStream DashRelease { get; set; } = null!;
    [Export] public AudioStream DoubleSpin { get; set; } = null!;
    [Export] public AudioStream DropDash { get; set; } = null!;
    [Export] public AudioStream Drown { get; set; } = null!;
    [Export] public AudioStream Flight { get; set; } = null!;
    [Export] public AudioStream Flight2 { get; set; } = null!;
    [Export] public AudioStream Grab { get; set; } = null!;
    [Export] public AudioStream Hammer { get; set; } = null!;
    [Export] public AudioStream Hurt { get; set; } = null!;
    [Export] public AudioStream Jump { get; set; } = null!;
    [Export] public AudioStream Land { get; set; } = null!;
    [Export] public AudioStream RingLoss { get; set; } = null!;
    [Export] public AudioStream Roll { get; set; } = null!;
    [Export] public AudioStream ShieldBubble2 { get; set; } = null!;
    [Export] public AudioStream ShieldFire2 { get; set; } = null!;
    [Export] public AudioStream ShieldLightning2 { get; set; } = null!;
    [Export] public AudioStream Skid { get; set; } = null!;
    [Export] public AudioStream Slide { get; set; } = null!;
    [Export] public AudioStream Splash { get; set; } = null!;
    [Export] public AudioStream SpinCharge { get; set; } = null!;
    [Export] public AudioStream SpinRelease { get; set; } = null!;
    [Export] public AudioStream SuperCharacterBgm { get; set; } = null!;
    [Export] public AudioStream Transform { get; set; } = null!;
}
