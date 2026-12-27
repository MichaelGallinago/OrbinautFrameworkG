using Framework.Animations;
using Framework.Culling;
using Framework.GameObjects;
using Framework.Player;
using Framework.Rooms;
using Godot;

namespace Framework.Objects;

[GameObject]
[Culler(CullAction.Pause)]
public sealed partial class Points : AnimatedSprite2D
{
    public const int WaitTimerStart = 119;
    private const int MaxValueIndex = 2;

    private static readonly int[] ScoreTable = [100, 1000, 10000];

    private bool _revealed;
    private int _valueIndex;
    private int _waitTimer;

    [Export] private AudioStream _sound = null!;

    [Export]
    public int ValueIndex
    {
        get => _valueIndex;
        set
        {
            _valueIndex = Math.Clamp(value, 0, MaxValueIndex);
            if (SpriteFrames is null) return;

            int frameCount = SpriteFrames.GetFrameCount(Animator.DefaultAnimationName);
            if (frameCount > 0)
                Animator.RestoreFrame(Math.Clamp(_valueIndex, 0, frameCount - 1));
        }
    }

    public void ActivateSelf()
    {
        ActivateSelfCore();
        Visible = _revealed;
    }

    public void ReCreate()
    {
        ReCreateCore();
        _revealed = false;
        Visible = false;
        _waitTimer = WaitTimerStart;
    }

    public void EarlyUpdatePost()
    {
        Game game = Game.Current;

        if (!_revealed)
        {
            TryReveal(game);
            return;
        }

        if (game.AdvanceBaseStep && --_waitTimer < 0)
            Destroy();
    }

    public override void _EnterTree()
    {
        EnterTreeCore();


        _revealed = false;
        _waitTimer = WaitTimerStart;
        Visible = false;

        SpriteFrames? frames = SpriteFrames;
        if (frames is null) return;

        int frame = Math.Clamp(ValueIndex, 0, frames.GetFrameCount(Animator.DefaultAnimationName) - 1);
        Animator.SetFrames(frames);
        Animator.RestoreFrame(frame);
    }

    private void TryReveal(Game game)
    {
        Room room = Room.Current;
        Rect2 bounds = GetBoundingBox();
        float boundsLeft = MathF.Floor(bounds.Position.X);
        float boundsTop = MathF.Floor(bounds.Position.Y);
        float boundsRight = MathF.Floor(bounds.End.X) - 1f;
        float boundsBottom = MathF.Floor(bounds.End.Y) - 1f;

        foreach (PlayerNode player in room.Players)
            if (TryCollectByPlayer(game, player, boundsLeft, boundsTop, boundsRight, boundsBottom))
                return;
    }

    private bool TryCollectByPlayer(
        Game game,
        PlayerNode player,
        float boundsLeft,
        float boundsTop,
        float boundsRight,
        float boundsBottom)
    {
        if (player.IsControlDisabled) return false;

        var playerX = (int)MathF.Floor(player.Position.X);
        var playerY = (int)MathF.Floor(player.Position.Y);

        if (playerX < boundsLeft || playerY < boundsTop || playerX > boundsRight || playerY > boundsBottom)
            return false;

        game.Session.ScoreCount += ScoreTable[Math.Clamp(_valueIndex, 0, MaxValueIndex)];
        _revealed = true;
        Visible = true;

        Culler? culler = Culler;
        culler?.Action = CullAction.Destroy;

        game.Audio?.PlaySfx(_sound);
        return true;
    }
}
