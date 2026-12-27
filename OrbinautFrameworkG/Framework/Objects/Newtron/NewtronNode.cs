using Framework.Collision;
using Framework.Player;
using Framework.Rooms;
using Framework.Utilities;
using Godot;

namespace Framework.Objects.Newtron;

public sealed partial class NewtronNode : Enemy
{
    private const int FireVulnerableTicks = 20;
    private const int FireShotTicks = 60;
    private const int FireTotalTicks = 140;
    private const int FallDropTicks = 60;
    private const float BoundsHalfWidth = 20f;
    private const float BoundsWidth = 40f;
    private const float FloorBoundsHalfHeight = 8f;
    private const float FloorBoundsHeight = 15f;
    private const float DefaultBoundsHalfHeight = 16f;
    private const float DefaultBoundsHeight = 31f;
    private const float TargetRangeX = 128f;
    private const int FireLoopbackFrame = 6;
    private const int FallLoopbackFrame = 4;
    private const int TelegraphFrameDuration = 20;
    private const float ProjectileOffsetX = 20f;
    private const float ProjectileOffsetY = -8f;
    private const float FloorProbeOffsetY = 7f;
    private const int FlyFrameDuration = 3;
    private const float FlySpeed = 2f;
    private const float MinFloorStep = -8f;
    private const float MaxFloorStep = 12f;

    private bool _shotFlag;
    private Vector2 _spawnScale = Vector2.One;
    private int _stateTimer;
    private PlayerNode? _targetPlayer;
    private float _velocityY;

    [Export] private SpriteFrames _fallBlue = null!;
    [Export] private SpriteFrames _fallGreen = null!;
    [Export] private SpriteFrames _fireBlue = null!;
    [Export] private SpriteFrames _fireGreen = null!;
    [Export] private SpriteFrames _flyBlue = null!;
    [Export] private SpriteFrames _flyGreen = null!;
    [Export] private PackedScene _projectilePrefab = null!;

    public NewtronState State { get; set; } = NewtronState.FindTarget;

    [Export] public NewtronType Type { get; set; }
    [Export] public bool IsGreen { get; set; }

    public override void _Ready()
    {
        _spawnScale = Scale;

        if (Frame != 0) IsGreen = true;

        Visible = false;
    }

    public override void ReCreate()
    {
        Position = SpawnPosition;
        Scale = _spawnScale;
        State = NewtronState.FindTarget;
        _stateTimer = 0;
        _velocityY = 0f;
        _shotFlag = false;
        _targetPlayer = null;
        Visible = false;

        Animator.Clear(0);
    }

    public override Rect2 GetBoundingBox() =>
        State is NewtronState.Floor or NewtronState.Fly
            ? new Rect2(
                Position.X - BoundsHalfWidth, Position.Y - FloorBoundsHalfHeight,
                BoundsWidth, FloorBoundsHeight)
            : new Rect2(
                Position.X - BoundsHalfWidth, Position.Y - DefaultBoundsHalfHeight,
                BoundsWidth, DefaultBoundsHeight);

    public override void EarlyUpdatePost()
    {
        Game game = Game.Current;

        TileQuery? query = Room.Current.TileQuery;
        if (query is null) return;

        float stepScale = game.StepScale;

        switch (State)
        {
            case NewtronState.FindTarget: UpdateFindTarget(game); break;
            case NewtronState.Fire: UpdateFire(game); break;
            case NewtronState.Fall: UpdateFall(game, query, stepScale); break;
            case NewtronState.Floor:
            case NewtronState.Fly: UpdateFloorOrFly(query, stepScale); break;
        }
    }

    private void UpdateFindTarget(Game game)
    {
        PlayerNode? player = GetPlayerByFrameModulo(game);
        if (player is null) return;

        float distanceX = MathF.Floor(player.Position.X) - Position.X;
        if (MathF.Abs(distanceX) >= TargetRangeX) return;

        if (Type == NewtronType.Fire)
        {
            State = NewtronState.Fire;
            _stateTimer = 0;
            SpriteFrames fireFrames = IsGreen ? _fireGreen : _fireBlue;
            Animator.Start(fireFrames, 0, FireLoopbackFrame, TelegraphFrameDuration);
        }
        else
        {
            State = NewtronState.Fall;
            _stateTimer = 0;
            SpriteFrames fallFrames = IsGreen ? _fallGreen : _fallBlue;
            Animator.Start(fallFrames, 0, FallLoopbackFrame, TelegraphFrameDuration);
        }

        Visible = true;
        Scale = new Vector2(distanceX < 0f ? 1f : -1f, Scale.Y);
        _targetPlayer = player;
    }

    private void UpdateFire(Game game)
    {
        switch (_stateTimer)
        {
            case >= FireTotalTicks:
                Destroy();
                return;
            case >= FireShotTicks when !_shotFlag:
            {
                _shotFlag = true;
                float direction = Scale.X < 0f ? -1f : 1f;
                float spawnX = Position.X - ProjectileOffsetX * direction;
                float spawnY = Position.Y + ProjectileOffsetY;
                NewtronProjectile projectile =
                    Room.Current.SpawnObject<NewtronProjectile>(_projectilePrefab, spawnX, spawnY, ZIndex);
                projectile.SetFacing(direction);
                break;
            }
        }

        if (_stateTimer >= FireVulnerableTicks)
            base.EarlyUpdatePost();

        if (game.AdvanceBaseStep)
            _stateTimer++;
    }

    private void UpdateFall(Game game, TileQuery query, float stepScale)
    {
        if (_stateTimer < FallDropTicks)
        {
            if (_targetPlayer is not null)
            {
                float distanceX = MathF.Floor(_targetPlayer.Position.X) - Position.X;
                Scale = new Vector2(distanceX < 0f ? 1f : -1f, Scale.Y);
            }

            if (game.AdvanceBaseStep)
                _stateTimer++;

            return;
        }

        float nextVelocityY = _velocityY + Game.GlobalGravity * stepScale;
        float positionY = Position.Y + MathG.StepDeltaLagging(_velocityY, nextVelocityY, stepScale);
        Position = new Vector2(Position.X, positionY);
        _velocityY = nextVelocityY;

        Rect2 bounds = GetBoundingBox();
        float floorDistance = query.CheckVertical(Position.X, bounds.End.Y + FloorProbeOffsetY, 1);
        if (floorDistance >= 0f) return;

        Position = new Vector2(Position.X, Position.Y + floorDistance);
        State = NewtronState.Floor;
        _velocityY = 0f;

        SpriteFrames flyFrames = IsGreen ? _flyGreen : _flyBlue;
        Animator.Start(flyFrames, 0, 0, FlyFrameDuration);
    }

    private void UpdateFloorOrFly(TileQuery query, float stepScale)
    {
        base.EarlyUpdatePost();
        if (!IsAlive) return;

        float flyDirection = Scale.X < 0f ? -1f : 1f;
        Position = new Vector2(Position.X - FlySpeed * flyDirection * stepScale, Position.Y);

        if (State != NewtronState.Floor) return;

        Rect2 bounds = GetBoundingBox();
        float floorDistance = query.CheckVertical(Position.X, bounds.End.Y + FloorProbeOffsetY, 1);

        if (floorDistance is < MinFloorStep or >= MaxFloorStep)
            State = NewtronState.Fly;
        else
            Position = new Vector2(Position.X, Position.Y + floorDistance);
    }
}
