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
public sealed partial class WallNode : AnimatedSprite2D
{
    [Export] private bool _isDecorative;

    public void EarlyUpdatePost()
    {
        if (_isDecorative) return;

        foreach (PlayerNode player in Room.Current.Players)
            Solid.Resolve(player, SolidType.Sides);
    }


    public override void _Ready()
    {
        if (SpriteFrames is not null)
            Animator.Start(SpriteFrames, Frame, 0, 0);
    }
}
