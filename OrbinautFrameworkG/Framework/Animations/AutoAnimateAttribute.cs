namespace Framework.Animations;

/// <summary>
///     Automatically binds <see cref="Godot.AnimatedSprite2D.SpriteFrames" /> (and optionally starts playback)
///     on tree entry for an <see cref="Godot.AnimatedSprite2D" /> game object.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class AutoAnimateAttribute : Attribute
{
    public AutoAnimateAttribute()
    {
    }

    public AutoAnimateAttribute(int frameDuration, int loopback = 0, int startFrame = 0)
    {
        StartPlayback = true;
        FrameDuration = frameDuration;
        Loopback = loopback;
        StartFrame = startFrame;
    }

    public bool StartPlayback { get; }
    public int FrameDuration { get; }
    public int Loopback { get; }
    public int StartFrame { get; }
}
