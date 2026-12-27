using Framework.Animations;
using Framework.Core;
using Framework.GameObjects;
using Framework.Player.Enums;
using Godot;

namespace Framework.Player.Effects;

[GameObject]
[AutoAnimate(2)]
public partial class SpinDashDust : AnimatedSprite2D
{
    public SpinDashDust()
    {
        MaxAllowedGameState = GameState.StopObjects;
    }

    public IGameObject? Player { get; set; }

    public virtual void EarlyUpdatePre()
    {
        if (Player is not PlayerNode { IsAlive: true } player || player.Action != PlayerAction.SpinDash)
            Destroy();
    }

    public virtual void LateUpdatePre()
    {
        IGameObject? player = Player;
        if (player is not PlayerNode node || !node.IsAlive) return;

        Position = new Vector2(node.Position.X, node.Position.Y + node.RadiusY);
        Scale = new Vector2(node.Facing, node.Scale.Y);
    }
}
