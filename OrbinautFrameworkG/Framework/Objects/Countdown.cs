using Framework.Camera;
using Framework.GameObjects;
using Framework.Rooms;
using Godot;

namespace Framework.Objects;

[GameObject]
public sealed partial class Countdown : AnimatedSprite2D
{
    private const int LifetimeTicks = 60;
    private const int BlinkStartTick = 13;
    private const int BlinkGroupTicks = 8;

    private int _displayTimer;
    private bool _offsetCaptured;
    private Vector2 _screenOffset;

    public void EarlyUpdatePost()
    {
        Game game = Game.Current;
        if (game.AdvanceBaseStep && ++_displayTimer > LifetimeTicks)
        {
            Destroy();
            return;
        }

        View? view = Room.Current.GetView();
        if (view is null || !view.Visible) return;

        if (!_offsetCaptured)
        {
            _screenOffset = new Vector2(
                MathF.Floor(Position.X - view.FinalX),
                MathF.Floor(Position.Y - view.FinalY));
            _offsetCaptured = true;
        }

        Position = new Vector2(view.FinalX + _screenOffset.X, view.FinalY + _screenOffset.Y);
        Visible = _displayTimer <= BlinkStartTick - 1 ||
                  (int)MathF.Floor((_displayTimer - BlinkStartTick) / (float)BlinkGroupTicks) % 2 == 1;
    }

    public override void _EnterTree()
    {
        EnterTreeCore();

        if (SpriteFrames is not null)
            Animator.SetFrames(SpriteFrames);
    }

    public new void SetFrame(int frame) => Animator.RestoreFrame(frame);
}
