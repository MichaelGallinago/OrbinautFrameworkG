using Framework.Animations;
using Framework.GameObjects;
using Framework.Utilities;
using Godot;

namespace Framework.Objects.Capsule;

[GameObject]
[AutoAnimate(1)]
public sealed partial class CapsuleLock : AnimatedSprite2D
{
    private float _velocityX;
    private float _velocityY;

    public void EarlyUpdatePost()
    {
        Game game = Game.Current;

        float stepScale = game.StepScale;
        float nextVelocityY = _velocityX != 0f ? _velocityY + Game.GlobalGravity * stepScale : _velocityY;

        Position = new Vector2(
            Position.X + _velocityX * stepScale,
            Position.Y + MathG.StepDeltaLagging(_velocityY, nextVelocityY, stepScale));

        if (_velocityX == 0f) return;

        if (IsDrawn())
            _velocityY = nextVelocityY;
        else
            Destroy();
    }

    public void Launch(float velocityX, float velocityY)
    {
        _velocityX = velocityX;
        _velocityY = velocityY;
    }
}
