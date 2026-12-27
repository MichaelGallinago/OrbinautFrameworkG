using Framework.Animations;
using Framework.Core;
using Framework.GameObjects;
using Framework.Player.Enums;
using Godot;

namespace Framework.Player.Effects;

[GameObject]
public partial class SuperStar : AnimatedSprite2D
{
    private const int FrameDuration = 2;

    private int _cycleTimer;
    private int _frameCount;

    public SuperStar()
    {
        MaxAllowedGameState = GameState.StopObjects;
    }

    public PlayerNode? Player { get; set; }

    public virtual void EarlyUpdatePre()
    {
        PlayerNode? player = Player;
        bool isCycleComplete = _cycleTimer >= _frameCount * FrameDuration;

        if (player is null || !player.IsAlive || player.SuperTimer <= 0)
        {
            if (isCycleComplete)
            {
                Destroy();
                return;
            }
        }
        else if (player.Action != PlayerAction.Dash && Math.Abs(player.Speed) >= player.TopSpeed)
        {
            if (isCycleComplete)
            {
                _cycleTimer = 0;
                SpriteFrames? frames = SpriteFrames;
                if (frames is not null)
                    Animator.Start(frames, 0, 0, FrameDuration);
            }

            if (_cycleTimer == 0)
                Position = player.Position;
        }
        else if (isCycleComplete)
        {
            Animator.Clear(_frameCount - 1);
        }

        if (Game.Current.AdvanceBaseStep && _cycleTimer < _frameCount * FrameDuration)
            _cycleTimer++;
    }

    public override void _EnterTree()
    {
        EnterTreeCore();

        _frameCount = SpriteFrames.GetFrameCount(Animator.DefaultAnimationName);
        _cycleTimer = _frameCount * FrameDuration;

        Animator.SetFrames(SpriteFrames);
        Animator.RestoreFrame(_frameCount - 1);
    }
}
