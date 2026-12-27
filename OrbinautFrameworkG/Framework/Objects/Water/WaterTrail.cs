using Framework.Animations;
using Framework.Core;
using Framework.GameObjects;
using Framework.Player;
using Godot;

namespace Framework.Objects.Water;

[GameObject]
[AutoAnimate(3)]
public sealed partial class WaterTrail : AnimatedSprite2D
{
    private const int SoundInterval = 16;
    private const int SoundPhase = 3;

    [Export] private AudioStream _sound = null!;

    public PlayerNode? Player { get; set; }

    public void EarlyUpdatePost()
    {
        Game game = Game.Current;
        PlayerNode? player = Player;

        if (player is null || !player.IsAlive || !player.RunOnWater)
        {
            game.Audio?.StopSfx(_sound);
            Destroy();
            return;
        }

        if (game.AdvanceBaseStep && (game.FrameCounter + SoundPhase) % SoundInterval == 0)
            game.Audio?.PlaySfx(_sound);
    }

    public void LateUpdatePre()
    {
        PlayerNode? player = Player;
        if (player is null || !player.IsAlive) return;

        Position = new Vector2(player.Position.X, player.Position.Y + player.RadiusY);
        Scale = new Vector2(player.Facing, 1f);
    }

    public override void _Ready()
    {
        MaxAllowedGameState = GameState.StopObjects;
    }
}
