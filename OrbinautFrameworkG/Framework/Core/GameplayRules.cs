using Framework.Player.Enums;

namespace Framework.Core;

/// <summary>
///     Configurable gameplay physics, camera, and mechanic flags.
/// </summary>
public sealed class GameplayRules
{
    public PhysicsSet PlayerPhysics { get; set; } = PhysicsSet.S2;
    public RotationMode RotationMode { get; set; } = RotationMode.Classic;
    public CpuBehaviour CpuBehaviour { get; set; } = CpuBehaviour.S3;
    public bool Dash { get; set; } = true;
    public bool SpinDash { get; set; } = true;
    public bool SpeedCap { get; set; }
    public bool RollSpeedCap { get; set; } = true;
    public bool DropDash { get; set; }
    public bool DoubleSpin { get; set; } = true;
    public bool RollLock { get; set; } = true;
    public bool BetterSolidCollision { get; set; }
    public bool BetterAngleSnap { get; set; }
    public bool CdCamera { get; set; }
    public bool CdTimer { get; set; }

    /// <summary>
    ///     Copies all rule settings from <paramref name="source" />.
    /// </summary>
    public void CopyFrom(GameplayRules source)
    {
        PlayerPhysics = source.PlayerPhysics;
        RotationMode = source.RotationMode;
        CpuBehaviour = source.CpuBehaviour;
        Dash = source.Dash;
        SpinDash = source.SpinDash;
        SpeedCap = source.SpeedCap;
        RollSpeedCap = source.RollSpeedCap;
        DropDash = source.DropDash;
        DoubleSpin = source.DoubleSpin;
        RollLock = source.RollLock;
        BetterSolidCollision = source.BetterSolidCollision;
        BetterAngleSnap = source.BetterAngleSnap;
        CdCamera = source.CdCamera;
        CdTimer = source.CdTimer;
    }
}
