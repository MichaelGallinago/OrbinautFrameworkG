using Framework.Animations;
using Framework.Player;
using Framework.Rooms;
using Godot;

namespace Framework.Objects.Buzzer;

[AutoAnimate]
public sealed partial class BuzzerNode : Enemy
{
    private const float MinShootRangeX = 40f;
    private const float MaxShootRangeX = 48f;
    private const float ProjectileOffsetX = 5f;
    private const float ProjectileOffsetY = 26f;
    private const int DefaultMoveTimer = 256;
    private const int ShootDuration = 50;
    private const int ShootFireTimer = 20;
    private const int TurnTriggerTimer = 15;
    private const int TurnDuration = 30;
    private const int FlameFrameCount = 3;

    private int _flameTimer = -1;
    private int _moveTimer = DefaultMoveTimer;
    private bool _shotFlag = true;
    private int _shotTimer;
    private Vector2 _spawnScale = Vector2.One;
    private int _turnTimer;

    [Export] private PackedScene _projectilePrefab = null!;

    public BuzzerState State { get; private set; } = BuzzerState.Roam;

    [Export] public AnimatedSprite2D FlameSprite { get; set; } = null!;

    public override void _Ready()
    {
        _spawnScale = Scale;

        FlameSprite.UseParentMaterial = true;
        FlameSprite.Centered = true;
        FlameSprite.Visible = false;
    }

    public override void ReCreate()
    {
        Position = SpawnPosition;
        Scale = _spawnScale;
        State = BuzzerState.Roam;
        _moveTimer = DefaultMoveTimer;
        _turnTimer = 0;
        _shotTimer = 0;
        _flameTimer = -1;
        _shotFlag = true;

        Animator.RestoreFrame(0);
        FlameSprite.Visible = true;
    }

    public override void EarlyUpdatePost()
    {
        base.EarlyUpdatePost();
        if (!IsAlive) return;

        Game game = Game.Current;

        if (game.AdvanceBaseStep && _turnTimer <= 0)
            _flameTimer++;

        switch (State)
        {
            case BuzzerState.Roam:
                UpdateRoam(game);
                break;

            case BuzzerState.Shoot:
                UpdateShoot(game);
                break;
        }

        UpdateFlame();
    }

    private void UpdateRoam(Game game)
    {
        BeginShoot(game);

        if (game.AdvanceBaseStep)
            _turnTimer--;

        if (_turnTimer >= 0)
        {
            if (!game.AdvanceBaseStep || _turnTimer != TurnTriggerTimer) return;
            _moveTimer = DefaultMoveTimer;
            _shotFlag = true;
            Scale = new Vector2(-Scale.X, Scale.Y);

            return;
        }

        if (game.AdvanceBaseStep)
            _moveTimer--;

        if (_moveTimer > 0)
        {
            float direction = Scale.X < 0f ? -1f : 1f;
            Position = new Vector2(Position.X - direction * game.StepScale, Position.Y);
        }
        else
        {
            _turnTimer = TurnDuration;
            _flameTimer = -1;
        }
    }

    private void BeginShoot(Game game)
    {
        if (!_shotFlag) return;

        PlayerNode? player = GetPlayerByFrameModulo(game);
        if (player is null) return;

        float distanceX = Position.X - MathF.Floor(player.Position.X);
        float absoluteDistanceX = MathF.Abs(distanceX);
        float direction = Scale.X < 0f ? -1f : 1f;

        if (absoluteDistanceX is < MinShootRangeX or > MaxShootRangeX ||
            MathF.Sign(distanceX) != MathF.Sign(direction)) return;

        State = BuzzerState.Shoot;
        _shotTimer = ShootDuration;
        _shotFlag = false;
        Animator.RestoreFrame(1);
    }

    private void UpdateShoot(Game game)
    {
        if (!game.AdvanceBaseStep) return;

        if (--_shotTimer < 0)
        {
            State = BuzzerState.Roam;
            Animator.RestoreFrame(0);
        }
        else if (_shotTimer == ShootFireTimer)
        {
            float direction = Scale.X < 0f ? -1f : 1f;
            float spawnX = Position.X + ProjectileOffsetX * direction;
            float spawnY = Position.Y + ProjectileOffsetY;
            Room.Current.SpawnObject<BuzzerProjectile>(_projectilePrefab, spawnX, spawnY, ZIndex).SetFacing(direction);
        }
    }

    private void UpdateFlame()
    {
        if (_turnTimer > 0)
        {
            FlameSprite.Visible = false;
            return;
        }

        FlameSprite.Visible = true;
        FlameSprite.Frame = (_flameTimer % FlameFrameCount + FlameFrameCount) % FlameFrameCount;
    }
}
