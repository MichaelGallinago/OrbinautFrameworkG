using Godot;

namespace Framework.Rooms;

/// <summary>
///     Encapsulates a collection of spawnable prefabs for debug placement mode.
/// </summary>
[Tool]
[GlobalClass]
public sealed partial class DebugSpawnResource : Resource
{
    [Export] public PackedScene[] Objects { get; set; } = [];
}
