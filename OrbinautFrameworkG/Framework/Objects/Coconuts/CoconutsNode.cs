using Framework.Animations;
using Framework.Player;
using Framework.Rooms;
using Godot;

namespace Framework.Objects.Coconuts;

[AutoAnimate(1)]
public sealed partial class CoconutsNode : Enemy
{
    private const int DefaultStateTimer = 16;
    private const int ThrowWindupTimer = 8;
    private const int AttackCooldown = 32;
    private const int ThrowPrepareHandFrame = 2;
    private const int ClimbFrameDuration = 6;
    private const float AttackOffsetX = 96f;
    private const float AttackRangeX = 192f;
    private const float ProjectileOffsetX = 11f;
    private const float ProjectileOffsetY = -13f;

    private static readonly float[] ClimbVelocities = [-1f, 1f, -1f, 1f, -1f, 1f];
    private static readonly byte[] ClimbDurations = [32, 24, 16, 40, 32, 16];

    private bool _attackFlag;
    private int _attackTimer;
    private int _climbTableIndex;
    private int _handFrame;
    private Vector2 _spawnScale = Vector2.One;
    private int _stateTimer = DefaultStateTimer;
    private float _velocityY;

    [Export] private PackedScene _projectilePrefab = null!;

    public CoconutsState State { get; private set; } = CoconutsState.Idle;

    [Export] public AnimatedSprite2D? HandSprite { get; set; }

    public override void _Ready()
    {
        _spawnScale = Scale;

        if (HandSprite is null) return;
        HandSprite.UseParentMaterial = true;
        HandSprite.Centered = true;
    }

    public override void ReCreate()
    {
        Position = SpawnPosition;
        Scale = _spawnScale;
        State = CoconutsState.Idle;
        _stateTimer = DefaultStateTimer;
        _velocityY = 0f;
        _climbTableIndex = 0;
        _attackTimer = 0;
        _attackFlag = false;
        _handFrame = 0;

        Animator.Clear(0);
        HandSprite?.Frame = 0;
    }

    public override void EarlyUpdatePost()
    {
        base.EarlyUpdatePost();
        if (!IsAlive) return;

        Game game = Game.Current;
        float stepScale = game.StepScale;

        switch (State)
        {
            case CoconutsState.Idle:
                UpdateIdle(game);
                break;

            case CoconutsState.StartClimb:
                StartClimb();
                break;

            case CoconutsState.Climb:
                UpdateClimb(game, stepScale);
                break;

            case CoconutsState.StartThrow:
                StartThrow();
                break;

            case CoconutsState.Throw:
                UpdateThrow(game);
                break;
        }

        HandSprite?.Frame = _handFrame;
    }

    private void UpdateIdle(Game game)
    {
        PlayerNode? player = GetNearestPlayer();
        if (player is not null)
        {
            float distanceX = Position.X - MathF.Floor(player.Position.X);
            float totalDistanceX = distanceX + AttackOffsetX;

            float distanceSign = MathF.Sign(distanceX);
            if (distanceSign != 0f)
                Scale = new Vector2(distanceSign, Scale.Y);

            if (totalDistanceX is >= 0f and < AttackRangeX)
            {
                if (_attackTimer == 0)
                {
                    State = CoconutsState.StartThrow;
                    return;
                }

                if (game.AdvanceBaseStep)
                    _attackTimer--;
            }
        }

        if (game.AdvanceBaseStep && --_stateTimer < 0)
            State = CoconutsState.StartClimb;
    }

    private void StartClimb()
    {
        if (_climbTableIndex >= ClimbVelocities.Length)
            _climbTableIndex = 0;

        _velocityY = ClimbVelocities[_climbTableIndex];
        _stateTimer = ClimbDurations[_climbTableIndex];
        _climbTableIndex++;
        State = CoconutsState.Climb;

        Animator.Start(SpriteFrames, 0, 0, ClimbFrameDuration);
    }

    private void UpdateClimb(Game game, float stepScale)
    {
        if (game.AdvanceBaseStep && --_stateTimer == 0)
        {
            State = CoconutsState.Idle;
            _stateTimer = DefaultStateTimer;
            Animator.Clear(0);
            return;
        }

        _handFrame = Animator.Frame;
        Position = new Vector2(Position.X, Position.Y + _velocityY * stepScale);
    }

    private void StartThrow()
    {
        State = CoconutsState.Throw;
        _stateTimer = ThrowWindupTimer;
        _attackTimer = AttackCooldown;
        _handFrame = ThrowPrepareHandFrame;
    }

    private void UpdateThrow(Game game)
    {
        if (!game.AdvanceBaseStep || --_stateTimer >= 0) return;

        if (!_attackFlag)
        {
            _attackFlag = true;
            _stateTimer = ThrowWindupTimer;
            _handFrame = Animator.Frame;

            float direction = Scale.X < 0f ? -1f : 1f;
            float spawnX = Position.X + ProjectileOffsetX * direction;
            float spawnY = Position.Y + ProjectileOffsetY;

            Room.Current.SpawnObject<CoconutsProjectile>(_projectilePrefab, spawnX, spawnY, ZIndex)
                .SetFacing(direction);
        }
        else
        {
            State = CoconutsState.StartClimb;
            _attackFlag = false;
        }
    }
}
