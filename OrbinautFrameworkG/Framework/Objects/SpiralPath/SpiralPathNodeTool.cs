using Framework.Animations;
using Framework.GameObjects;
using Framework.Player.Debug;
using Framework.Utilities;
using Godot;

namespace Framework.Objects.SpiralPath;

[Tool]
[EditorRedraw(EditorRedrawTriggers.Visibility)]
public sealed partial class SpiralPathNode : IDebugFramesProvider
{
    [Export]
    private SpriteFrames? Frames
    {
        get;
        set
        {
            field = value;
            this.QueueRedrawInEditor();
        }
    }

    public SpriteFrames? DebugFrames => Frames;

    public override void _Draw()
    {
        if (!Engine.IsEditorHint() || !Visible) return;
        if (Frames is null || !Frames.HasAnimation(Animator.DefaultAnimationName) ||
            Frames.GetFrameCount(Animator.DefaultAnimationName) == 0) return;

        Texture2D? texture = Frames.GetFrameTexture(Animator.DefaultAnimationName, 0);
        if (texture is null) return;

        Vector2 offset = OriginSpriteFrames.GetCenterOffset(Frames);
        DrawTexture(texture, -texture.GetSize() * 0.5f + offset);
    }
}
