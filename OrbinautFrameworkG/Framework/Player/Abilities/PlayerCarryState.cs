using Framework.GameObjects;
using Framework.Player.Enums;

namespace Framework.Player.Abilities;

/// <summary>
///     Manages the carried or carrying relationship between players.
/// </summary>
public sealed class PlayerCarryState
{
    public const int DefaultCooldown = 60;
    public const int ReleaseCooldown = 18;

    public IGameObject? Target { get; set; }
    public int Cooldown { get; set; }
    public float TargetX { get; set; }
    public float TargetY { get; set; }

    public void Reset()
    {
        Target = null;
        Cooldown = 0;
        TargetX = 0f;
        TargetY = 0f;
    }

    public void FreeTarget()
    {
        if (Target is PlayerNode carried)
            carried.State = PlayerState.Default;
    }

    public void ResetFlags()
    {
        Target = null;
        Cooldown = DefaultCooldown;
    }

    public void Clear()
    {
        if (Target is null) return;

        FreeTarget();
        ResetFlags();
    }
}
