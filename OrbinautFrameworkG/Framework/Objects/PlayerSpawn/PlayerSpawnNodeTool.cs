using Framework.Animations;
using Framework.GameObjects;
using Framework.Utilities;
using Godot;

namespace Framework.Objects.PlayerSpawn;

[Tool]
[EditorRedraw(EditorRedrawTriggers.Visibility)]
public sealed partial class PlayerSpawnNode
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

    public override void _Draw()
    {
        if (!EngineState.IsEditor || !Visible) return;
        if (Frames is null || !Frames.HasAnimation(Animator.DefaultAnimationName)) return;

        int frameCount = Frames.GetFrameCount(Animator.DefaultAnimationName);
        if (frameCount == 0) return;

        int frameIndex = (Frame % frameCount + frameCount) % frameCount;
        Texture2D? texture = Frames.GetFrameTexture(Animator.DefaultAnimationName, frameIndex);
        if (texture is null) return;

        Vector2 offset = OriginSpriteFrames.GetCenterOffset(Frames);
        DrawTexture(texture, -texture.GetSize() * 0.5f + offset);
    }
}
