using Framework.Animations;
using Framework.Collision;
using Framework.Rooms;
using Framework.Utilities;
using Godot;

namespace Framework.Objects.MotoBug;

[AutoAnimate(8)]
public sealed partial class MotoBugNode : Enemy
{
    private const int MoveFrameDuration = 8;
    private const int WaitDuration = 59;
    private const int SmokeInterval = 15;
    private const float MaxFloorStep = 12f;
    private const float MinFloorStep = -8f;
    private const float SmokeOffsetX = 19f;

    private int _moveTimer;
    private int _smokeTimer;
    private Vector2 _spawnScale = Vector2.One;
    private float _velocityX;
    private float _velocityY;

    public MotoBugState State { get; private set; } = MotoBugState.Init;

    public override void _Ready()
    {
        _spawnScale = Scale;
    }

    public override void ReCreate()
    {
        Position = SpawnPosition;
        Scale = _spawnScale;
        State = MotoBugState.Init;
        _moveTimer = 0;
        _smokeTimer = 0;
        _velocityX = 0f;
        _velocityY = 0f;

        Animator.Clear(0);
    }

    public override void EarlyUpdatePost()
    {
        base.EarlyUpdatePost();
        if (!IsAlive) return;

        Game game = Game.Current;

        TileQuery? query = Room.Current.TileQuery;
        if (query is null) return;

        switch (State)
        {
            case MotoBugState.Init: UpdateInit(query, game.StepScale); break;
            case MotoBugState.Wait: UpdateWait(game); break;
            case MotoBugState.Roam: UpdateRoam(game, query, game.StepScale); break;
        }
    }

    private void UpdateInit(TileQuery query, float stepScale)
    {
        float nextVelocityY = _velocityY + Game.GlobalGravity * stepScale;
        float positionY = Position.Y + MathG.StepDeltaLagging(_velocityY, nextVelocityY, stepScale);
        Position = new Vector2(Position.X, positionY);
        _velocityY = nextVelocityY;

        Rect2 bounds = GetBoundingBox();
        float floorDistance = query.CheckVertical(Position.X, bounds.End.Y - 1f, 1);

        if (floorDistance >= 0f) return;

        Position = new Vector2(Position.X, Position.Y + floorDistance);
        _velocityY = 0f;
        State = MotoBugState.Wait;
        Scale = new Vector2(-Scale.X, Scale.Y);
    }

    private void UpdateWait(Game game)
    {
        if (!game.AdvanceBaseStep || --_moveTimer >= 0) return;

        Scale = new Vector2(-Scale.X, Scale.Y);
        Visible = true;
        State = MotoBugState.Roam;
        _velocityX = -(Scale.X < 0f ? -1f : 1f);

        Animator.Start(SpriteFrames, 0, 0, MoveFrameDuration);
    }

    private void UpdateRoam(Game game, TileQuery query, float stepScale)
    {
        Position = new Vector2(Position.X + _velocityX * stepScale, Position.Y);

        Rect2 bounds = GetBoundingBox();
        float floorDistance = query.CheckVertical(Position.X, bounds.End.Y - 1f, 1);

        if (floorDistance is >= MaxFloorStep or < MinFloorStep)
        {
            State = MotoBugState.Wait;
            _moveTimer = WaitDuration;
            _velocityX *= -1f;
            Animator.Clear(0);
            return;
        }

        Position = new Vector2(Position.X, Position.Y + floorDistance);

        if (!game.AdvanceBaseStep || --_smokeTimer >= 0) return;

        _smokeTimer = SmokeInterval;
        float direction = Scale.X < 0f ? -1f : 1f;
        Room.Current.SpawnObject<MotoBugSmoke>(Position.X + SmokeOffsetX * direction, Position.Y, ZIndex);
    }
}
