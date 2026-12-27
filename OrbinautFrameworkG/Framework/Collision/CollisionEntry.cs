using Godot;

namespace Framework.Collision;

[GlobalClass]
public sealed partial class CollisionEntry : Resource
{
    [Export] public TileSet TileSet { get; set; } = null!;
    [Export] public TileDataResource Data { get; set; } = null!;
}
