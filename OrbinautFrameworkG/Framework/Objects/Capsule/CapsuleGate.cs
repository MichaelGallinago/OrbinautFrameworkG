using Framework.GameObjects;
using Godot;

namespace Framework.Objects.Capsule;

[GameObject]
public sealed partial class CapsuleGate : AnimatedSprite2D
{
    private const int OpenLoopbackFrame = 2;
    private const int OpenFrameDuration = 4;

    public void EarlyUpdatePost()
    {
        if (Animator.Timer < 0)
            Destroy();
    }

    public override void _Ready()
    {
        SpriteFrames? frames = SpriteFrames;
        if (frames is not null)
            Animator.SetFrames(frames);
    }

    public void StartOpening()
    {
        SpriteFrames? frames = SpriteFrames;
        if (frames is not null)
            Animator.Start(frames, 0, OpenLoopbackFrame, OpenFrameDuration);
    }
}
