using Framework.Player;
using Framework.Rooms;
using Godot;

namespace Framework.Objects.BuzzBomber;

public sealed partial class BuzzBomberNode : Enemy
{
    private const int AnimationFrameDuration = 2;
    private const int RoamDuration = 127;
    private const int HoverDuration = 59;
    private const int FireDelay = 29;
    private const float ProjectileOffsetX = 29f;
    private const float ProjectileOffsetY = 28f;
    private const float RoamSpeed = 4f;
    private const float FireRangeX = 96f;

    private bool _shotFlag;
    private Vector2 _spawnScale = Vector2.One;
    private int _stateTimer;

    [Export] private SpriteFrames _hoverFrames = null!;
    [Export] private SpriteFrames _roamFrames = null!;
    [Export] private SpriteFrames _fireFrames = null!;
    [Export] private PackedScene _projectilePrefab = null!;

    public BuzzBomberState State { get; private set; } = BuzzBomberState.Hover;
    public BuzzBomberProjectile? Projectile { get; set; }

    public override void _Ready()
    {
        _spawnScale = Scale;

        Animator.Start(_hoverFrames, 0, 0, AnimationFrameDuration);
    }

    public override void ReCreate()
    {
        ClearProjectile();
        Position = SpawnPosition;
        Scale = _spawnScale;
        State = BuzzBomberState.Hover;
        _stateTimer = 0;
        _shotFlag = false;
        Animator.Start(_hoverFrames, 0, 0, AnimationFrameDuration);
    }

    public override void OnCulled()
    {
        base.OnCulled();
        ClearProjectile();
    }

    public override void Destroy()
    {
        ClearProjectile();
        base.Destroy();
    }

    public override void EarlyUpdatePost()
    {
        base.EarlyUpdatePost();
        if (!IsAlive)
        {
            ClearProjectile();
            return;
        }

        Game game = Game.Current;

        switch (State)
        {
            case BuzzBomberState.Hover:
                UpdateHover(game);
                break;

            case BuzzBomberState.Fire:
                UpdateFire(game);
                break;

            case BuzzBomberState.Roam:
                UpdateRoam(game);
                break;
        }

        if (Projectile is { IsAlive: true, HasFired: true })
            Projectile = null;
    }

    private void UpdateHover(Game game)
    {
        if (!game.AdvanceBaseStep || --_stateTimer >= 0) return;

        State = BuzzBomberState.Roam;
        _stateTimer = RoamDuration;
        Animator.Start(_roamFrames, 0, 0, AnimationFrameDuration);
    }

    private void UpdateFire(Game game)
    {
        if (!game.AdvanceBaseStep || --_stateTimer >= 0) return;

        float direction = Scale.X < 0f ? -1f : 1f;
        float spawnX = Position.X - ProjectileOffsetX * direction;
        float spawnY = Position.Y + ProjectileOffsetY;
        Projectile = Room.Current.SpawnObject<BuzzBomberProjectile>(_projectilePrefab, spawnX, spawnY, ZIndex);
        Projectile.SetFacing(direction);

        State = BuzzBomberState.Hover;
        _stateTimer = HoverDuration;
        _shotFlag = true;
        Animator.Start(_fireFrames, 0, 0, AnimationFrameDuration);
    }

    private void UpdateRoam(Game game)
    {
        if (game.AdvanceBaseStep && --_stateTimer < 0)
        {
            Scale = new Vector2(-Scale.X, Scale.Y);
            State = BuzzBomberState.Hover;
            _shotFlag = false;
            _stateTimer = HoverDuration;
            Animator.Start(_hoverFrames, 0, 0, AnimationFrameDuration);
            return;
        }

        Position = new Vector2(Position.X - RoamSpeed * (Scale.X < 0f ? -1f : 1f) * game.StepScale, Position.Y);

        if (_shotFlag) return;

        PlayerNode? player = GetPlayerByFrameModulo(game);
        if (player is null) return;

        float distanceX = Position.X - MathF.Floor(player.Position.X);
        if (MathF.Abs(distanceX) >= FireRangeX || !IsDrawn()) return;

        State = BuzzBomberState.Fire;
        _stateTimer = FireDelay;
        Animator.Start(_hoverFrames, 0, 0, AnimationFrameDuration);
    }

    private void ClearProjectile()
    {
        if (Projectile is { IsAlive: true } projectile)
            projectile.Destroy();

        Projectile = null;
    }
}
