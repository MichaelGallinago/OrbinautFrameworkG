using Framework.Animations;
using Framework.Core;
using Framework.Culling;
using Framework.GameObjects;
using Framework.Rooms;
using Godot;

namespace Framework.Objects.Water;

[GameObject]
[Culler(CullAction.Destroy)]
[AutoAnimate(4, 6)]
public sealed partial class WaterSplash : AnimatedSprite2D
{
    public void EarlyUpdatePost()
    {
        if (Animator.Timer < 0)
        {
            Destroy();
            return;
        }

        float? waterLevel = Room.Current.WaterLevel;
        if (waterLevel is not null)
            Position = new Vector2(Position.X, waterLevel.Value);
    }

    public override void _Ready()
    {
        MaxAllowedGameState = GameState.StopObjects;
    }
}
