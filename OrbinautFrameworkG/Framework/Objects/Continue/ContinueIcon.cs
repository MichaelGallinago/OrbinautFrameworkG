using Framework.GameObjects;
using Framework.Player.Enums;
using Godot;

namespace Framework.Objects.Continue;

[GameObject]
public sealed partial class ContinueIcon : AnimatedSprite2D
{
    private const int AnimationDuration = 20;

    [Export] public SpriteFrames SonicFrames { get; private set; } = null!;
    [Export] public SpriteFrames TailsFrames { get; private set; } = null!;
    [Export] public SpriteFrames KnucklesFrames { get; private set; } = null!;
    [Export] public SpriteFrames AmyFrames { get; private set; } = null!;

    public override void _Ready()
    {
        Game game = Game.Current;
        PlayerCharacter playerCharacter = game.Session.PlayerMain;

        SpriteFrames frames = playerCharacter switch
        {
            PlayerCharacter.Tails => TailsFrames,
            PlayerCharacter.Knuckles => KnucklesFrames,
            PlayerCharacter.Amy => AmyFrames,
            _ => SonicFrames
        };

        Animator.Start(frames, 0, 0, AnimationDuration);
    }
}
