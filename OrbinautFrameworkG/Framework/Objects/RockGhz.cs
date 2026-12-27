using Framework.Culling;
using Framework.GameObjects;
using Framework.Objects.Solid;
using Framework.Player;
using Framework.Rooms;
using Godot;

namespace Framework.Objects;

[GameObject]
[Solid]
[Culler(CullAction.Pause)]
public sealed partial class RockGhz : Sprite2D
{
    public void EarlyUpdatePost()
    {
        foreach (PlayerNode player in Room.Current.Players)
            Solid.Resolve(player, SolidType.Full);
    }
}
