using Framework.Animations;
using Framework.GameObjects;
using Framework.Objects.Solid;
using Framework.Player;
using Framework.Rooms;
using Godot;

namespace Framework.Objects.Capsule;

[GameObject]
[Solid]
[AutoAnimate(1)]
public sealed partial class CapsuleButton : AnimatedSprite2D
{
    private const int PressedOffset = 8;


    public bool IsPressed { get; private set; }

    public void EarlyUpdatePost()
    {
        IsPressed = false;

        foreach (PlayerNode player in Room.Current.Players)
            UpdatePlayer(player);

        Position = new Vector2(Position.X, SpawnPosition.Y + (IsPressed ? PressedOffset : 0f));
    }

    public void Reset() => IsPressed = false;

    private void UpdatePlayer(PlayerNode player)
    {
        if (player.OnObject == this)
            IsPressed = true;

        Solid.Resolve(player, SolidType.Full);
    }
}
