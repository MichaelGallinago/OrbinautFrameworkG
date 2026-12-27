using Framework.Animations;
using Framework.Core;
using Framework.Culling;
using Framework.Fade;
using Framework.GameObjects;
using Framework.Player;
using Framework.Player.Collision;
using Framework.Player.Enums;
using Framework.Rooms;
using Godot;
using StageDirector = Framework.Rooms.StageDirectors.StageDirector;

namespace Framework.Objects.GiantRing;

[GameObject]
[Culler(CullAction.Pause)]
public sealed partial class GiantRingNode : AnimatedSprite2D
{
    private const int WaitTimer = 32;
    private const int FlashLoopbackFrame = 7;
    private const int FlashFrameDuration = 2;
    private const int SpinFrameDuration = 6;
    private const int AllEmeralds = 7;
    private const int EmeraldBonusRings = 50;
    private const int MaxRings = 999;

    private int _flashTimer;
    private int _frameCount;
    private int _waitTimer;

    [Export] private SpriteFrames _frames = null!;
    [Export] private SpriteFrames _flashFrames = null!;
    [Export] private AudioStream _ringSound = null!;
    [Export] private AudioStream _warpSound = null!;

    public GiantRingState State { get; private set; }

    public void EarlyUpdatePost()
    {
        Game game = Game.Current;

        switch (State)
        {
            case GiantRingState.Idle:
                UpdateIdle(game);
                break;

            case GiantRingState.Entry:
                UpdateEntry(game);
                break;
        }
    }

    public void LateUpdatePre()
    {
        if (State != GiantRingState.Idle || _frameCount <= 0) return;

        Animator.RestoreFrame(Game.Current.FrameCounter / SpinFrameDuration % _frameCount);
    }

    public override void _Ready()
    {
        base._Ready();

        Game game = Game.Current;
        if (!game.GiantRings.IsCollected(this)) return;

        IsAlive = false;
        Room.Current.UnregisterObject(this);
        QueueFree();
    }

    public override void _EnterTree()
    {
        EnterTreeCore();


        State = GiantRingState.Idle;
        _waitTimer = WaitTimer;

        _frameCount = _frames.GetFrameCount(Animator.DefaultAnimationName);
        Animator.SetFrames(_frames);
    }

    private void UpdateIdle(Game game)
    {
        PlayerNode? player = Room.Current.GetPlayer(0);
        if (player is null) return;

        Rect2 bounds = GetBoundingBox();
        if (!PlayerCollision.CollisionPlayer(player, false,
                bounds.Position.X, bounds.Position.Y,
                bounds.End.X, bounds.End.Y)) return;

        game.Audio?.PlaySfx(_ringSound);

        game.GiantRings.Add(this);

        if (game.Session.EmeraldCount >= AllEmeralds)
        {
            Destroy();
            game.Session.PlayerRings = Math.Min(game.Session.PlayerRings + EmeraldBonusRings, MaxRings);
            return;
        }

        BeginSpecialStageEntry(game, player);
    }

    private void BeginSpecialStageEntry(Game game, PlayerNode player)
    {
        player.Visible = false;
        player.State = PlayerState.ManualNoInteract;

        Animator.Start(_flashFrames, 0, FlashLoopbackFrame, FlashFrameDuration);

        _flashTimer = (FlashLoopbackFrame + 1) * FlashFrameDuration;
        game.GiantRings.EntryPosition = Position;

        StageDirector? director = StageDirector.Current;
        float top = director?.TopBound[0] ?? 0f;
        float bottom = director?.BottomBound[0] ?? Room.Current.RoomHeight;
        float left = director?.LeftBound[0] ?? 0f;
        float right = director?.RightBound[0] ?? Room.Current.RoomWidth;
        game.GiantRings.SavedState = new CheckpointData(
            Position.X, Position.Y, game.FrameCounter, top, bottom, left, right, 0);

        State = GiantRingState.Entry;
    }

    private void UpdateEntry(Game game)
    {
        if (_flashTimer > 0)
        {
            if (game.AdvanceBaseStep)
                _flashTimer--;

            return;
        }

        Visible = false;

        if (!game.AdvanceBaseStep || --_waitTimer != 0) return;
        game.Audio?.StopBgm(1f);
        game.Audio?.PlaySfx(_warpSound);
        game.Fade.PerformWhite(FadeDirection.Out, 1, OnFadeToSpecialStage);
    }

    private bool OnFadeToSpecialStage()
    {
        Game game = Game.Current;

        if (game.Audio is not null && game.Audio.IsSfxPlaying(_warpSound)) return false;

        game.ChangeScene(game.Catalog.SpecialStageScene);
        return true;
    }
}
