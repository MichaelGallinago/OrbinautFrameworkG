using Framework.Animations;
using Framework.GameObjects;
using Framework.Utilities;
using Godot;

namespace Framework.Objects.PlayerSpawn;

[Tool]
[EditorRedraw(EditorRedrawTriggers.Visibility)]
public sealed partial class PlayerSpawnDebug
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
        if (Frames is null || !Frames.HasAnimation(Animator.DefaultAnimationName) ||
            Frames.GetFrameCount(Animator.DefaultAnimationName) == 0) return;

        Texture2D? texture = Frames.GetFrameTexture(Animator.DefaultAnimationName, 0);
        if (texture is null) return;

        Vector2 offset = OriginSpriteFrames.GetCenterOffset(Frames);
        DrawTexture(texture, -texture.GetSize() * 0.5f + offset);
    }
}
