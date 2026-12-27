using Godot;

namespace Framework.Objects;

/// <summary>
///     Configures a pre-warmed object pool entry on a <see cref="Rooms.Room" />.
/// </summary>
[Tool]
[GlobalClass]
public sealed partial class PoolEntry : Resource
{
    public const int DefaultInitialCapacity = 8;

    [Export] public PackedScene Prefab { get; set; } = null!;

    [Export(PropertyHint.Range, "1,256,1,or_greater")]
    public int InitialCapacity { get; set; } = DefaultInitialCapacity;
}
