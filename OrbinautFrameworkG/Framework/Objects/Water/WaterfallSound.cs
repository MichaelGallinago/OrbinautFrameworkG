using Framework.Culling;
using Framework.GameObjects;
using Godot;

namespace Framework.Objects.Water;

[GameObject]
[Culler(CullAction.Pause)]
public sealed partial class WaterfallSound : Node2D
{
    private const int SoundInterval = 64;

    [Export] private AudioStream _sound = null!;


    public void EarlyUpdatePost()
    {
        Game game = Game.Current;
        if (!game.AdvanceBaseStep || game.FrameCounter % SoundInterval != 0) return;

        game.Audio?.PlaySfx(_sound);
    }
}
