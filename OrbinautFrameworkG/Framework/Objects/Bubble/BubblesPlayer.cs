using Framework.Core;
using Framework.GameObjects;
using Framework.Player;
using Framework.Player.Enums;
using Framework.Rooms;
using Framework.Utilities;
using Godot;

namespace Framework.Objects.Bubble;

[GameObject]
public sealed partial class BubblesPlayer : Node2D
{
    private const int CountdownStartAir = 720;
    private const int CountdownAirStep = 120;
    private const int BubbleAirStep = 60;
    private const int FollowUpChanceMax = 1;
    private const int FollowUpDelayMin = 1;
    private const int FollowUpDelayMax = 16;
    private const int CountdownReplaceChance = 3;
    private const int NoAirSpawnLimit = 12;
    private const int NoAirTimerMax = 15;
    private const int NoAirDelayMin = 0;
    private const int NoAirDelayMax = 7;
    private const float NoAirOffsetY = -12f;
    private const float MouthOffsetX = 6f;
    private const int DrowningMediumChance = 3;
    private const int BubbleZIndex = -49;

    private int _bubblesSpawnedNoAir;
    private int _countdownBubbleFrame;
    private int _nextBubbleTimer;
    private int _nextBubbleTimerNoAir;
    private bool _spawnCountdownBubble;

    [Export] private PackedScene _bubblePrefab = null!;

    public PlayerNode? Player { get; set; }

    public void EarlyUpdatePost()
    {
        Game game = Game.Current;
        PlayerNode? player = Player;

        if (player is null || !player.IsAlive || !player.IsUnderwater)
        {
            Destroy();
            return;
        }

        if (game.Session.GetPlayerShield(player.PlayerIndex) == ShieldType.Bubble) return;

        PlayerState playerState = player.State;
        if (playerState is PlayerState.Hurt or PlayerState.DebugMode) return;

        if (!game.AdvanceBaseStep) return;

        int facing = player.Facing;
        int spawnDirection = player.IsForcedRoll ? 1 : facing;
        float x = player.Position.X + MouthOffsetX * facing;
        float y = player.Position.Y;
        int airTimer = player.AirTimer;

        if (airTimer > 0)
            UpdateAirBubbles(airTimer, x, y, spawnDirection);
        else if (_bubblesSpawnedNoAir < NoAirSpawnLimit)
            UpdateDrowningBubbles(x, y, spawnDirection);
    }

    public override void _Ready()
    {
        MaxAllowedGameState = GameState.StopObjects;

        _nextBubbleTimerNoAir = GameRandom.Next(NoAirTimerMax);
        _nextBubbleTimer = 0;
        _bubblesSpawnedNoAir = 0;
        _countdownBubbleFrame = 0;
        _spawnCountdownBubble = false;
    }

    private void UpdateAirBubbles(int airTimer, float x, float y, int spawnDirection)
    {
        if (airTimer <= CountdownStartAir && airTimer % CountdownAirStep == 0)
        {
            if (airTimer == CountdownStartAir)
                _countdownBubbleFrame = 0;

            _spawnCountdownBubble = true;
        }

        if (_nextBubbleTimer >= 0)
            _nextBubbleTimer--;

        if (airTimer % BubbleAirStep != 0 && _nextBubbleTimer != 0) return;

        if (_nextBubbleTimer < 0 && GameRandom.Next(FollowUpChanceMax) > 0)
            _nextBubbleTimer = GameRandom.Range(FollowUpDelayMin, FollowUpDelayMax);

        BubbleType type =
            _spawnCountdownBubble && (_nextBubbleTimer <= 0 || GameRandom.Next(CountdownReplaceChance) == 0)
                ? BubbleType.Countdown
                : BubbleType.Small;

        BubbleNode bubble = Room.Current.SpawnObject<BubbleNode>(_bubblePrefab, x, y);
        bubble.Type = type;
        bubble.WobbleDirection = spawnDirection;
        bubble.CountdownFrame = _countdownBubbleFrame;

        if (type != BubbleType.Countdown) return;

        _countdownBubbleFrame++;
        _spawnCountdownBubble = false;
    }

    private void UpdateDrowningBubbles(float x, float y, int spawnDirection)
    {
        if (_nextBubbleTimerNoAir > 0)
        {
            _nextBubbleTimerNoAir--;
            return;
        }

        BubbleType type = GameRandom.Next(DrowningMediumChance) > 0 ? BubbleType.Small : BubbleType.Medium;

        BubbleNode bubble = Room.Current.SpawnObject<BubbleNode>(_bubblePrefab, x, y + NoAirOffsetY);
        bubble.Type = type;
        bubble.ZAsRelative = false;
        bubble.ZIndex = BubbleZIndex;
        bubble.WobbleDirection = spawnDirection;

        _bubblesSpawnedNoAir++;
        _nextBubbleTimerNoAir = GameRandom.Range(NoAirDelayMin, NoAirDelayMax);
    }
}
