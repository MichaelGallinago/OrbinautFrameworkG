using Framework.Audio;
using Framework.Culling;
using Framework.GameObjects;
using Framework.Player;
using Framework.Player.Enums;
using Framework.Rooms;
using Godot;

namespace Framework.Objects.Bubble;

[GameObject]
[Culler(CullAction.Destroy)]
public sealed partial class BubbleNode : AnimatedSprite2D
{
    private const int BurstLoopbackFrame = 1;
    private const int BurstFrameDuration = 6;
    private const int BurstTotalDuration = 12;
    private const int CountdownLoopbackFrame = 4;
    private const int CountdownFrameDuration = 6;
    private const int CountdownTotalDuration = 30;
    private const int BubbleLoopbackFrame = 5;
    private const int BubbleFrameDuration = 15;
    private const int FreeFrameOffset = 1;
    private const int FramesPerType = 2;
    private const int BgmChannel = 0;
    private const int GroundLockDuration = 35;
    private const float RiseSpeed = -0.53125f;

    private static readonly sbyte[] WobbleData =
    [
        0, 0, 0, 0, 0, 0, 1, 1, 1, 1, 1, 2, 2, 2, 2, 2,
        2, 2, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3,
        3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 2,
        2, 2, 2, 2, 2, 2, 1, 1, 1, 1, 1, 0, 0, 0, 0, 0,
        0, -1, -1, -1, -1, -1, -2, -2, -2, -2, -2, -3, -3, -3, -3, -3,
        -3, -3, -4, -4, -4, -4, -4, -4, -4, -4, -4, -4, -4, -4, -4, -4,
        -4, -4, -4, -4, -4, -4, -4, -4, -4, -4, -4, -4, -4, -4, -4, -3,
        -3, -3, -3, -3, -3, -2, -2, -2, -2, -2, -1, -1, -1, -1, -1, -1
    ];

    private int _burstTimer;
    private bool _bursting;
    private bool _isFullGrown;
    private int _lifeTimer;
    private float _velocityY = RiseSpeed;
    private int _wobbleOffset;

    [Export] private SpriteFrames _frames = null!;
    [Export] private SpriteFrames _burstFrames = null!;
    [Export] private SpriteFrames _countdownFrames = null!;
    [Export] private PackedScene _countdownPrefab = null!;
    [Export] private AudioStream _breatheSound = null!;

    public int CountdownFrame { get; set; }
    public int WobbleDirection { get; set; } = 1;

    [Export] public BubbleType Type { get; set; }

    public void EarlyUpdatePost()
    {
        Game game = Game.Current;

        if (_bursting)
        {
            if (game.AdvanceBaseStep && ++_burstTimer >= BurstTotalDuration)
                Destroy();
            return;
        }

        if (CheckWaterSurface()) return;

        if (game.AdvanceBaseStep)
        {
            _wobbleOffset++;
            _wobbleOffset %= WobbleData.Length - 1;
            _lifeTimer++;
        }

        Position = new Vector2(
            SpawnPosition.X + WobbleData[_wobbleOffset] * WobbleDirection,
            Position.Y + _velocityY * game.StepScale);

        if (UpdateGrowthOrCountdown()) return;

        if (Type != BubbleType.Large || !_isFullGrown) return;

        CheckPlayerBreathe(game);
    }

    public override void _Ready()
    {
        if (Type == BubbleType.Countdown)
        {
            Animator.Start(_countdownFrames, 0, CountdownLoopbackFrame, CountdownFrameDuration);
            return;
        }

        Animator.Start(_frames, Type == BubbleType.Large ? 1 : 0, BubbleLoopbackFrame, BubbleFrameDuration);
    }

    private bool CheckWaterSurface()
    {
        float? waterLevel = Room.Current.WaterLevel;
        if (Type == BubbleType.Countdown || waterLevel is null ||
            MathF.Floor(Position.Y) >= waterLevel.Value) return false;

        if (_isFullGrown && Type == BubbleType.Large)
            Burst();
        else
            Destroy();

        return true;
    }

    private bool UpdateGrowthOrCountdown()
    {
        if (Type == BubbleType.Countdown)
        {
            if (_lifeTimer < CountdownTotalDuration) return false;

            Countdown countdown = Room.Current.SpawnObject<Countdown>(_countdownPrefab, Position.X, Position.Y);
            countdown.SetFrame(CountdownFrame);

            Destroy();
            return true;
        }

        int freezeTicks = Type == BubbleType.Large
            ? (BubbleLoopbackFrame - 1) * BubbleFrameDuration
            : (FreeFrameOffset + (int)Type * FramesPerType) * BubbleFrameDuration;

        if (_isFullGrown || _lifeTimer < freezeTicks) return false;

        _isFullGrown = true;
        if (Type != BubbleType.Large)
            Animator.Clear(FreeFrameOffset + (int)Type * FramesPerType);

        return false;
    }

    private void CheckPlayerBreathe(Game game)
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
        if (!player.IsInteractable || game.Session.GetPlayerShield(player.PlayerIndex) == ShieldType.Bubble)
            return false;

        var playerX = (int)MathF.Floor(player.Position.X);
        var playerY = (int)MathF.Floor(player.Position.Y);

        if (playerX < boundsLeft || playerY < boundsTop || playerX > boundsRight || playerY > boundsBottom)
            return false;

        Burst();

        if (player.PlayerIndex == 0)
        {
            AudioSystem? audio = game.Audio;
            AudioStream drowning = player.Sounds.BgmDrowning;
            if (audio is not null && audio.GetBgmChannelStream(BgmChannel) == drowning)
                player.RestartBgm(game.Stage.BgmTrack);
        }

        if (player.Action != PlayerAction.Flight && !player.IsTrueGlide())
        {
            player.Animation = PlayerAnimation.Breathe;
            player.ResetSubstate();
        }

        player.AirTimer = PlayerNode.AirTimerDefault;
        player.GroundLockTimer = GroundLockDuration;
        player.VelocityX = 0f;
        player.VelocityY = 0f;
        player.Speed = 0f;

        game.Audio?.PlaySfx(_breatheSound);
        return true;
    }

    private void Burst()
    {
        _bursting = true;
        _burstTimer = 0;
        Animator.Start(_burstFrames, 0, BurstLoopbackFrame, BurstFrameDuration);
    }
}
