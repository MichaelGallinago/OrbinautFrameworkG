using Framework.Animations;
using Framework.Collision;
using Framework.Culling;
using Framework.GameObjects;
using Framework.Objects.Sparkle;
using Framework.Player;
using Framework.Player.Collision;
using Framework.Player.Enums;
using Framework.Rooms;
using Framework.Utilities;
using Godot;

namespace Framework.Objects.Ring;

[GameObject]
[Culler(CullAction.Pause)]
public sealed partial class RingNode : AnimatedSprite2D, IPoolable
{
    public const int DefaultZIndex = -10;
    public const int DroppedZIndex = -30;
    private const int SpinFrameDuration = 6;
    private const int MaxRings = 999;
    private const int SpillBlockThreshold = 226;
    private const int SpillDurationBase = 512;
    private const int BounceCheckMask = 3;
    private const float DropGravity = 0.09375f;
    private const float BounceRatio = -0.75f;
    private const float AttractFast = 0.75f;
    private const float AttractSlow = 0.1875f;
    private const float AttractDistance = 64f;
    private const float SpriteHalfSize = 8f;
    private const float SpriteSize = 16f;
    private const float CollectCheckDistance = 64f;
    private const float FloorProbeOffsetY = 2f;

    private static int _lastSpinFrameCounter = -1;
    private static int _lastSpinStep;
    private int _cachedFrameCount;

    private TileQuery? _tileQuery;

    [Export] private AudioStream _ringRightSound = null!;
    [Export] private AudioStream _ringLeftSound = null!;

    public RingState State { get; set; }
    public float VelocityX { get; set; }
    public float VelocityY { get; set; }

    public void EarlyUpdatePost()
    {
        Game game = Game.Current;

        if (game.Session.RingSpillCounter < SpillBlockThreshold && TryCollect(game)) return;

        switch (State)
        {
            case RingState.Static:
            case RingState.Attracted: UpdateStatic(game); break;
            case RingState.Dropped: UpdateDropped(game); break;
        }

        if (State != RingState.Dropped)
            UpdateSpin(game);
    }

    public Rect2 GetSpriteRect()
    {
        Vector2 position = Position;
        return new Rect2(position.X - SpriteHalfSize, position.Y - SpriteHalfSize, SpriteSize, SpriteSize);
    }

    public void ResetForPool(int? zIndex = null)
    {
        ZAsRelative = true;
        ZIndex = zIndex ?? DefaultZIndex;
        State = RingState.Static;
        VelocityX = 0f;
        VelocityY = 0f;
        Visible = true;

        SpriteFrames? frames = SpriteFrames;
        if (frames is not null)
            Animator.SetFrames(frames);
        Animator.Clear(0);

        if (_tileQuery is null && Room.HasCurrent)
            _tileQuery = Room.Current.TileQuery;
    }

    public void OnReturnedToPool() => Culler?.Action = CullAction.Pause;

    public override void _EnterTree()
    {
        EnterTreeCore();


        State = RingState.Static;
        VelocityX = 0f;
        VelocityY = 0f;

        SpriteFrames? frames = SpriteFrames;
        if (frames is not null)
        {
            _cachedFrameCount = frames.GetFrameCount(Animator.DefaultAnimationName);
            Animator.SetFrames(frames);
        }
        else
        {
            _cachedFrameCount = 0;
        }

        _tileQuery = Room.HasCurrent ? Room.Current.TileQuery : null;
    }

    private bool TryCollect(Game game)
    {
        Room room = Room.Current;
        Vector2 position = Position;
        Rect2 bounds = GetBoundingBox();
        float boundsLeft = bounds.Position.X;
        float boundsTop = bounds.Position.Y;
        float boundsRight = bounds.End.X;
        float boundsBottom = bounds.End.Y;
        foreach (PlayerNode player in room.Players)
            if (TryCollectByPlayer(game, room, player, position, boundsLeft, boundsTop, boundsRight, boundsBottom))
                return true;

        return false;
    }

    private bool TryCollectByPlayer(
        Game game,
        Room room,
        PlayerNode player,
        Vector2 position,
        float boundsLeft,
        float boundsTop,
        float boundsRight,
        float boundsBottom)
    {
        Vector2 playerPosition = player.Position;
        if (MathF.Abs(position.X - playerPosition.X) > CollectCheckDistance ||
            MathF.Abs(position.Y - playerPosition.Y) > CollectCheckDistance)
            return false;

        bool useExtraMask = State == RingState.Dropped &&
                            (player.ShieldState == ShieldState.DoubleSpin ||
                             player.Action == PlayerAction.HammerSpin);

        if (!PlayerCollision.CollisionPlayer(player, useExtraMask, boundsLeft, boundsTop, boundsRight, boundsBottom))
            return false;

        if (game.Session.PlayerRings < MaxRings)
            game.Session.PlayerRings++;

        game.Audio?.PlayRing(_ringRightSound, _ringLeftSound);

        room.SpawnObject<SparkleNode>(position.X, position.Y);

        Destroy();
        return true;
    }

    private void UpdateStatic(Game game)
    {
        ShieldType shield = game.Session.GetPlayerShield(0);
        if (State == RingState.Static && shield != ShieldType.Lightning) return;

        PlayerNode? player = Room.Current.GetPlayer(0);
        if (player is null) return;

        var x = (int)MathF.Floor(Position.X);
        var y = (int)MathF.Floor(Position.Y);
        var playerX = (int)MathF.Floor(player.Position.X);
        var playerY = (int)MathF.Floor(player.Position.Y);

        if (State == RingState.Static && !TryBeginAttraction(x, y, playerX, playerY)) return;

        float stepScale = game.StepScale;
        float previousVelocityX = VelocityX;
        float previousVelocityY = VelocityY;

        if (shield == ShieldType.Lightning)
            AccelerateTowardPlayer(x, y, playerX, playerY, stepScale);

        Position = new Vector2(
            Position.X + MathG.StepDelta(previousVelocityX, VelocityX, stepScale),
            Position.Y + MathG.StepDelta(previousVelocityY, VelocityY, stepScale));
    }

    private bool TryBeginAttraction(int x, int y, int playerX, int playerY)
    {
        int deltaX = x - playerX;
        int deltaY = y - playerY;
        if (deltaX * deltaX + deltaY * deltaY >= (int)(AttractDistance * AttractDistance)) return false;

        State = RingState.Attracted;

        Culler? culler = Culler;
        culler?.Action = CullAction.Destroy;
        return true;
    }

    private void AccelerateTowardPlayer(int x, int y, int playerX, int playerY, float stepScale)
    {
        VelocityX = AccelerateAxis(VelocityX, x, playerX, stepScale);
        VelocityY = AccelerateAxis(VelocityY, y, playerY, stepScale);
    }

    private static float AccelerateAxis(float velocity, int coord, int targetCoord, float stepScale)
    {
        bool moveNegative = coord >= targetCoord;
        bool useFast = moveNegative ? velocity >= 0f : velocity < 0f;
        float delta = (useFast ? AttractFast : AttractSlow) * stepScale;
        return moveNegative ? velocity - delta : velocity + delta;
    }

    private void UpdateDropped(Game game)
    {
        int spillTimer = game.Session.RingSpillCounter;
        if (spillTimer == 0)
        {
            Destroy();
            return;
        }

        Animate(spillTimer);

        float stepScale = game.StepScale;
        float nextVelocityY = VelocityY + DropGravity * stepScale;

        Position = new Vector2(
            Position.X + VelocityX * stepScale,
            Position.Y + MathG.StepDeltaLagging(VelocityY, nextVelocityY, stepScale));
        VelocityY = nextVelocityY;

        CheckCollision(spillTimer);
    }

    private void Animate(int spillTimer)
    {
        SpriteFrames? frames = SpriteFrames;
        int targetDuration = SpillDurationBase / spillTimer;
        if (frames is not null && Animator.Timer == 0)
            Animator.Start(frames, 0, 0, targetDuration);
        else
            Animator.Duration = targetDuration;
    }

    private void CheckCollision(int spillTimer)
    {
        if (VelocityY < 0f || (spillTimer & BounceCheckMask) != 0) return;

        TileQuery? tileQuery = Room.Current.TileQuery ?? _tileQuery;
        if (tileQuery is null) return;

        float checkY = GetBoundingBox().End.Y + FloorProbeOffsetY - 1f;
        float floorDistance = tileQuery.CheckVertical(Position.X, checkY, 1);
        Bounce(floorDistance);
    }

    private void Bounce(float floorDistance)
    {
        if (floorDistance >= 0f) return;
        Position = new Vector2(Position.X, Position.Y + floorDistance);
        VelocityY *= BounceRatio;
    }

    private void UpdateSpin(Game game)
    {
        int frameCount = _cachedFrameCount;
        if (frameCount <= 0) return;

        int frameCounter = game.FrameCounter;
        if (frameCounter != _lastSpinFrameCounter)
        {
            _lastSpinFrameCounter = frameCounter;
            _lastSpinStep = frameCounter / SpinFrameDuration;
        }

        int targetFrame = _lastSpinStep % frameCount;
        if (Animator.Frame != targetFrame)
            Animator.RestoreFrame(targetFrame);
    }
}
