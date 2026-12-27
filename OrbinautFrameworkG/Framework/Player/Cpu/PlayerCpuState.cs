using Framework.GameObjects;
using Framework.Player.Enums;

namespace Framework.Player.Cpu;

/// <summary>
///     Holds AI companion CPU state, timers, and target references.
/// </summary>
public sealed class PlayerCpuState
{
    public IGameObject? Target { get; set; }
    public CpuState State { get; set; } = CpuState.Main;
    public bool IsCpu { get; set; }
    public int TimerRespawn { get; set; }
    public int ControlTimer { get; set; }
    public bool AutoJump { get; set; }

    public void Reset()
    {
        Target = null;
        State = CpuState.Main;
        TimerRespawn = 0;
        ControlTimer = 0;
        AutoJump = false;
    }
}
