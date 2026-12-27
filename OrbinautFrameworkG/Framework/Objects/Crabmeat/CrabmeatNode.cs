using Framework.Collision;
using Framework.Rooms;
using Framework.Utilities;
using Godot;

namespace Framework.Objects.Crabmeat;

public sealed partial class CrabmeatNode : Enemy
{
    private const float MoveSpeed = 0.5f;
    private const float SlopeThresholdAngle = 6f * MathG.AngleIncrement;
    private const int WaitFireDuration = 59;
    private const int MoveDuration = 127;
    private const float ProjectileOffsetX = 10f;
    private const int MoveFrameDuration = 16;
    private const float EdgeProbeLeftOffset = 16f;
    private const float EdgeProbeRightOffset = 15f;
    private const float MinFloorStep = -8f;
    private const float MaxFloorStep = 12f;

    private float _angle;
    private bool _shotFlag = true;
    private Vector2 _spawnScale = Vector2.One;
    private int _stateTimer;
    private float _velocityX = MoveSpeed;
    private float _velocityY;

    [Export] private SpriteFrames _idleFrames = null!;
    [Export] private SpriteFrames _moveFrames = null!;
    [Export] private SpriteFrames _moveAngledFrames = null!;
    [Export] private SpriteFrames _fireFrames = null!;
    [Export] private PackedScene _projectilePrefab = null!;

    public CrabmeatState State { get; private set; } = CrabmeatState.Init;

    public override void _Ready()
    {
        _spawnScale = Scale;
        _velocityX = MoveSpeed * (_spawnScale.X < 0f ? -1f : 1f);

        Animator.SetFrames(_idleFrames);
    }

    public override void ReCreate()
    {
        Position = SpawnPosition;
        Scale = _spawnScale;
        State = CrabmeatState.Init;
        _stateTimer = 0;
        _shotFlag = true;
        _velocityX = MoveSpeed * (Scale.X < 0f ? -1f : 1f);
        _velocityY = 0f;
        _angle = 0f;

        Animator.SetFrames(_idleFrames);
        Animator.RestoreFrame(0);
    }

    public override void EarlyUpdatePost()
    {
        base.EarlyUpdatePost();
        if (!IsAlive) return;

        Game game = Game.Current;

        TileQuery? query = Room.Current.TileQuery;
        if (query is null) return;

        float stepScale = game.StepScale;

        switch (State)
        {
            case CrabmeatState.Init:
                UpdateInit(query, stepScale);
                break;

            case CrabmeatState.WaitOrFire:
                UpdateWaitOrFire(game);
                break;

            case CrabmeatState.Move:
                UpdateMove(game, query, stepScale);
                break;
        }
    }

    private bool IsOnSlope() => _angle is >= SlopeThresholdAngle and <= MathF.Tau - SlopeThresholdAngle;

    private void UpdateSprite()
    {
        if (IsOnSlope())
        {
            Scale = new Vector2(_angle >= MathF.PI ? -1f : 1f, Scale.Y);
            Animator.SetFrames(_moveAngledFrames);
        }
        else
        {
            Scale = new Vector2(1f, Scale.Y);
            Animator.SetFrames(_moveFrames);
        }
    }

    private void UpdateInit(TileQuery query, float stepScale)
    {
        float nextVelocityY = _velocityY + Game.GlobalGravity * stepScale;
        float deltaY = MathG.StepDeltaLagging(_velocityY, nextVelocityY, stepScale);
        Position = new Vector2(Position.X, Position.Y + deltaY);
        _velocityY = nextVelocityY;

        Rect2 bounds = GetBoundingBox();
        TileCheckResult floorData = query.CheckVerticalExtended(Position.X, bounds.End.Y - 1f, 1);

        if (floorData.Distance >= 0f) return;

        Position = new Vector2(Position.X, Position.Y + floorData.Distance);
        _angle = floorData.Angle;
        _velocityY = 0f;
        State = CrabmeatState.WaitOrFire;
    }

    private void UpdateWaitOrFire(Game game)
    {
        if (!game.AdvanceBaseStep || --_stateTimer >= 0) return;

        if (IsDrawn())
        {
            _shotFlag = !_shotFlag;
            if (_shotFlag)
            {
                Animator.SetFrames(_fireFrames);
                _stateTimer = WaitFireDuration;

                for (int direction = -1; direction <= 1; direction += 2)
                {
                    CrabmeatProjectile projectile = Room.Current.SpawnObject<CrabmeatProjectile>(
                        _projectilePrefab, Position.X + ProjectileOffsetX * direction, Position.Y, ZIndex);
                    projectile.SetFacing(direction);
                }

                return;
            }
        }

        Visible = true;
        _stateTimer = MoveDuration;
        _velocityX *= -1f;
        State = CrabmeatState.Move;

        UpdateSprite();

        SpriteFrames? frames = Animator.Frames;
        if (frames is not null)
            Animator.Start(frames, 0, 0, MoveFrameDuration);
    }

    private void UpdateMove(Game game, TileQuery query, float stepScale)
    {
        if (!game.AdvanceBaseStep || --_stateTimer >= 0)
        {
            Position = new Vector2(Position.X + _velocityX * stepScale, Position.Y);

            bool checkSide = _stateTimer % 2 == 0;
            float checkX = checkSide
                ? _velocityX < 0f ? Position.X - EdgeProbeLeftOffset : Position.X + EdgeProbeRightOffset
                : Position.X;

            Rect2 moveBounds = GetBoundingBox();
            TileCheckResult data = query.CheckVerticalExtended(checkX, moveBounds.End.Y - 1f, 1);

            if (!checkSide)
            {
                Position = new Vector2(Position.X, Position.Y + data.Distance);
                _angle = data.Angle;
                UpdateSprite();
                return;
            }

            if (data.Distance is >= MinFloorStep and < MaxFloorStep) return;
        }

        State = CrabmeatState.WaitOrFire;
        _stateTimer = WaitFireDuration;
        Animator.Clear(0);

        Animator.SetFrames(_idleFrames);
        Animator.RestoreFrame(IsOnSlope() ? 1 : 0);
    }
}
