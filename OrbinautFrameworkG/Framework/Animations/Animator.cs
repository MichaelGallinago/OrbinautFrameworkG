using Godot;

namespace Framework.Animations;

public sealed class Animator
{
    private const string AnimationNameString = "default";
    private const int StoppedTimer = -1;

    public static readonly StringName DefaultAnimationName = AnimationNameString;

    private int _frameCount;
    private int _loopback;
    private int _renderedFrame = -1;

    public Animator(AnimatedSprite2D sprite)
    {
#if TOOLS
        ArgumentNullException.ThrowIfNull(sprite);
#endif
        Sprite = sprite;
    }

    public AnimatedSprite2D Sprite { get; }
    public SpriteFrames? Frames { get; private set; }
    public int Frame { get; set; }
    public int PlayCount { get; private set; }
    public int Duration { get; set; }
    public int Timer { get; set; }

    private bool IsSpriteValid => GodotObject.IsInstanceValid(Sprite);

    /// <summary>
    ///     Starts playing the animation from the specified frame with given loopback and duration.
    ///     Does nothing (and reports an error) if the frames have no usable animation.
    /// </summary>
    /// <param name="frames">The SpriteFrames asset to animate.</param>
    /// <param name="startFrame">The initial frame index (clamped to the available frames).</param>
    /// <param name="loopback">The frame index to loop back to upon reaching the end.</param>
    /// <param name="frameDuration">The duration of each frame in game steps.</param>
    public void Start(SpriteFrames frames, int startFrame, int loopback, int frameDuration)
    {
        if (!IsSpriteValid) return;
        if (Frames != frames && !AttachFrames(frames)) return;

        Frame = Math.Clamp(startFrame, 0, _frameCount - 1);
        SetSpriteFrame(Frame);

        Duration = frameDuration;
        Timer = frameDuration;
        _loopback = loopback;
        PlayCount = 0;
    }

    /// <summary>
    ///     Changes the active animation frames without resetting the current frame index.
    /// </summary>
    /// <param name="frames">The new SpriteFrames asset to display.</param>
    public void SetFrames(SpriteFrames frames)
    {
        if (Frames == frames || !IsSpriteValid || !AttachFrames(frames)) return;

        Frame = Math.Min(Frame, _frameCount - 1);
        SetSpriteFrame(Frame);
    }

    /// <summary>
    ///     Restarts the animation from frame 0.
    /// </summary>
    /// <param name="clearPlayCount">Whether to reset the completed play count to zero.</param>
    public void Restart(bool clearPlayCount = true)
    {
        if (!IsSpriteValid) return;

        ShowFrame(0);
        Timer = Duration;

        if (clearPlayCount)
            PlayCount = 0;
    }

    /// <summary>
    ///     Clears animation state and sets a static frame.
    /// </summary>
    /// <param name="frame">The static frame index to display.</param>
    public void Clear(int frame)
    {
        if (!IsSpriteValid) return;

        ShowFrame(frame);
        Duration = 0;
        Timer = 0;
        PlayCount = 0;
    }

    /// <summary>
    ///     Resets the cached frames reference, ensuring the next Start fully re-attaches to the sprite.
    /// </summary>
    public void ResetFrames()
    {
        Frames = null;
        _renderedFrame = -1;
    }

    /// <summary>
    ///     Synchronises the animated sprite node's visual frame with the logical frame index.
    /// </summary>
    public void SyncRenderFrame()
    {
        if (_renderedFrame == Frame || !IsSpriteValid) return;
        SetSpriteFrame(Frame);
    }

    /// <summary>
    ///     Directly sets the visual and logical frame index without altering the timer or duration.
    /// </summary>
    /// <param name="frame">The target frame index to restore.</param>
    public void RestoreFrame(int frame)
    {
        if (Frames is null || frame < 0 || frame >= _frameCount || Frame == frame) return;
        if (!IsSpriteValid) return;

        Frame = frame;
        SetSpriteFrame(frame);
    }

    /// <summary>
    ///     Advances animation timer and steps frames according to loopback settings.
    /// </summary>
    public void Update()
    {
        if (Duration <= 0 || Timer <= 0 || Frames is null) return;
        if (--Timer != 0) return;
        if (!IsSpriteValid) return;

        if (Frame != _frameCount - 1)
        {
            AdvanceTo(Frame + 1);
            return;
        }

        PlayCount++;

        if (Frame != _loopback)
        {
            AdvanceTo(_loopback);
            return;
        }

        Timer = StoppedTimer;
    }

    private bool AttachFrames(SpriteFrames frames)
    {
        if (!frames.HasAnimation(DefaultAnimationName))
        {
            var message = $"Animator: SpriteFrames '{frames.ResourcePath}' has no animation '{AnimationNameString}'.";
            GD.PushError(message);
            return false;
        }

        int framesCount = frames.GetFrameCount(DefaultAnimationName);
        if (framesCount == 0)
        {
            GD.PushError($"Animator: SpriteFrames '{frames.ResourcePath}' " +
                         $"has no frames in animation '{AnimationNameString}'.");
            return false;
        }

        Frames = frames;
        _frameCount = framesCount;
        Sprite.Stop();
        Sprite.SpriteFrames = frames;
        Sprite.Animation = DefaultAnimationName;
        _renderedFrame = -1;
        ApplyPivot(frames);
        return true;
    }

    private void ApplyPivot(SpriteFrames frames)
    {
        Sprite.Centered = true;
        Sprite.Offset = OriginSpriteFrames.GetCenterOffset(frames);
    }

    private void ShowFrame(int frame)
    {
        if (Frames is not null)
        {
            Sprite.Stop();
            SetSpriteFrame(frame);
        }

        Frame = frame;
    }

    private void AdvanceTo(int frame)
    {
        Frame = frame;
        Timer = Duration;
        if (!Game.DeferNativeTransforms)
            SetSpriteFrame(frame);
    }

    private void SetSpriteFrame(int frame)
    {
        Sprite.Frame = frame;
        _renderedFrame = frame;
    }
}
