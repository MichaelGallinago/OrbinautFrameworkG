using Framework.Animations;
using Framework.Culling;
using Framework.GameObjects;
using Framework.Objects.Solid;
using Framework.Player;
using Framework.Player.Enums;
using Framework.Rooms;
using Godot;

namespace Framework.Objects;

[GameObject]
[Solid(false)]
[Culler(CullAction.Pause)]
[AutoAnimate]
public sealed partial class InvisibleSolid : AnimatedSprite2D
{
    public void EarlyUpdatePost()
    {
        Room room = Room.Current;
        Visible = room.GetPlayer(0) is { State: PlayerState.DebugMode };

        foreach (PlayerNode player in room.Players)
            Solid.Resolve(player, SolidType.Full);
    }
}
