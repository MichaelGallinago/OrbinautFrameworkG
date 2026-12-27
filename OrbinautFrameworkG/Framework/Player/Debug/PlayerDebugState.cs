using Godot;

namespace Framework.Player.Debug;

/// <summary>
///     Encapsulates state and object catalogue for player debug placement mode.
/// </summary>
public sealed class PlayerDebugState
{
    public int Index { get; set; }
    public float Speed { get; set; }
    public PackedScene[] Prefabs { get; set; } = [];
    public int LastIndex { get; set; } = -1;

    public void Reset()
    {
        Index = 0;
        Speed = 0f;
        LastIndex = -1;
    }
}
