using Framework.Animations;
using Framework.Culling;
using Framework.GameObjects;
using Framework.Utilities;
using Godot;

namespace Framework.Objects.Piece;

[GameObject]
[Culler(CullAction.Destroy)]
public sealed partial class PieceNode : Node2D, IPoolable
{
    private bool _flicker;
    private float _velocityX;
    private float _velocityY;

    [Export] private Sprite2D _sprite = null!;

    public int WaitTime { get; private set; }

    public void EarlyUpdatePost()
    {
        Game game = Game.Current;

        if (WaitTime > 0)
        {
            if (game.AdvanceBaseStep)
                WaitTime--;
            return;
        }

        Visible = !_flicker || game.FrameCounter % 2 == 0;

        float stepScale = game.StepScale;
        float nextVelocityY = _velocityY + Game.GlobalGravity * stepScale;

        Position = new Vector2(
            Position.X + _velocityX * stepScale,
            Position.Y + MathG.StepDeltaLagging(_velocityY, nextVelocityY, stepScale));
        _velocityY = nextVelocityY;
    }

    public void ResetForPool(int? zIndex = null)
    {
        ZAsRelative = true;
        ZIndex = zIndex ?? 0;
        WaitTime = 0;
        _flicker = false;
        _velocityX = 0f;
        _velocityY = 0f;
        Visible = true;
        _sprite.Texture = null;
        _sprite.FlipH = false;
        _sprite.FlipV = false;
        _sprite.RegionEnabled = false;
    }

    public override void _EnterTree()
    {
        EnterTreeCore();
        _sprite.UseParentMaterial = true;
    }

    public void SetPiece(
        Texture2D texture,
        int startX, int startY, int width, int height,
        float velocityX, float velocityY, int delay,
        bool flipX, bool flipY, bool flicker)
    {
        WaitTime = delay;
        _flicker = flicker;
        _velocityX = velocityX;
        _velocityY = velocityY;

        _sprite.Centered = true;
        _sprite.FlipH = flipX;
        _sprite.FlipV = flipY;
        _sprite.RegionEnabled = true;
        _sprite.RegionRect = new Rect2(startX, startY, width, height);
        _sprite.Texture = texture;
    }

    public void SetPiece(
        SpriteFrames frames, int frame,
        int startX, int startY, int width, int height,
        float velocityX, float velocityY, int delay,
        bool flipX, bool flipY, bool flicker)
    {
        int frameCount = frames.GetFrameCount(Animator.DefaultAnimationName);
        int clampedFrame = Math.Clamp(frame, 0, Math.Max(0, frameCount - 1));
        Texture2D? texture = frames.GetFrameTexture(Animator.DefaultAnimationName, clampedFrame);
        if (texture is not null)
            SetPiece(texture, startX, startY, width, height, velocityX, velocityY, delay, flipX, flipY, flicker);
    }
}
