using Framework.Culling;
using Framework.GameObjects;
using Godot;
using StageDirector = Framework.Rooms.StageDirectors.StageDirector;

namespace Framework.Objects.Water;

[GameObject]
[Culler(CullAction.Pause)]
public sealed partial class Waterfall : AnimatedSprite2D
{
    [Export] private SpriteFrames _alphaFrames = null!;
    [Export] private SpriteFrames _normalFrames = null!;
    [Export] private bool _isLongWaterfall;
    [Export] private WaterfallSprite _sprite = WaterfallSprite.Alpha;

    public override void _Ready()
    {
        SpriteFrames frames = _sprite == WaterfallSprite.Alpha ? _alphaFrames : _normalFrames;
        Animator.SetFrames(frames);
        Animator.RestoreFrame(_isLongWaterfall ? 1 : 0);

        if (StageDirector.LevelPaletteMaterial is null) return;
        Material = StageDirector.LevelPaletteMaterial;
        UseParentMaterial = false;
    }
}
