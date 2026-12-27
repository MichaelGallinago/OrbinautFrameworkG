using Framework.Animations;
using Framework.Culling;
using Framework.Player;
using Framework.Player.Enums;
using Framework.Rooms;
using Framework.Utilities;
using Godot;

namespace Framework.Objects.Sol;

[AutoAnimate(1)]
public sealed partial class SolNode : Enemy
{
    private const int FireballCount = 4;
    private const int ThrowRawAngleDivisor = 256;
    private const float AngleStep = MathF.Tau / FireballCount;
    private const float OrbitRadius = 16f;
    private const float MoveSpeed = 0.25f;
    private const float ShootRangeX = 160f;
    private const float ShootRangeY = 80f;
    private const float ThrowSpeed = 2f;

    private readonly SolFireball?[] _fireballs = new SolFireball?[FireballCount];
    private Vector2 _spawnScale = Vector2.One;

    [Export] private SolFireball?[] _embeddedFireballs = [];
    [Export] private PackedScene? _fireballPrefab;

    public SolState State { get; private set; } = SolState.Roam;
    public float Angle { get; private set; }
    public IReadOnlyList<SolFireball?> Fireballs => _fireballs;

    public override void _Ready()
    {
        _spawnScale = Scale;
        SpawnFireballs();
    }

    public override void _ExitTree()
    {
        ClearFireballs();
        Array.Clear(_embeddedFireballs, 0, _embeddedFireballs.Length);
        base._ExitTree();
    }

    public override void ReCreate()
    {
        ClearFireballs();

        Position = SpawnPosition;
        Scale = _spawnScale;
        State = SolState.Roam;
        Angle = 0f;

        SpawnFireballs();
    }

    public override void OnCulled()
    {
        base.OnCulled();
        ClearFireballs();
    }

    public override void Destroy()
    {
        ClearFireballs();
        Array.Clear(_embeddedFireballs, 0, _embeddedFireballs.Length);
        base.Destroy();
    }

    public override void EarlyUpdatePost()
    {
        base.EarlyUpdatePost();
        if (!IsAlive)
        {
            ClearFireballs();
            return;
        }

        Game game = Game.Current;

        if (State == SolState.Roam)
            TryEnterShootState();

        float direction = Scale.X < 0f ? -1f : 1f;
        Position = new Vector2(Position.X - MoveSpeed * direction * game.StepScale, Position.Y);
        if (game.AdvanceBaseStep)
        {
            Angle = (Angle - MathG.AngleIncrement * direction) % MathF.Tau;
            if (Angle < 0f) Angle += MathF.Tau;
        }

        UpdateFireballs(direction);
    }

    private void SpawnFireballs()
    {
        for (var i = 0; i < FireballCount; i++)
        {
            float newAngle = (Angle + AngleStep * i) % MathF.Tau;
            if (newAngle < 0f) newAngle += MathF.Tau;
            float fireballX = MathG.OscillateX(Position.X, newAngle, OrbitRadius);
            float fireballY = MathG.OscillateY(Position.Y, newAngle, OrbitRadius);

            SolFireball? embedded = i < _embeddedFireballs.Length ? _embeddedFireballs[i] : null;
            if (embedded is not null && IsInstanceValid(embedded))
            {
                embedded.Position = new Vector2(fireballX, fireballY);
                embedded.ActivateSelf();
                _fireballs[i] = embedded;
                continue;
            }

            if (_fireballPrefab is null || !Room.HasCurrent) continue;

            _fireballs[i] = Room.Current.SpawnObject<SolFireball>(_fireballPrefab, fireballX, fireballY);
        }
    }

    private void ClearFireballs()
    {
        for (var i = 0; i < FireballCount; i++)
        {
            if (_fireballs[i] is { IsAlive: true } fireball)
            {
                if (fireball.GetParent() == this)
                    fireball.DeactivateSelf();
                else
                    fireball.Destroy();
            }

            _fireballs[i] = null;
        }
    }

    private void TryEnterShootState()
    {
        PlayerNode? player = Room.Current.GetPlayer(0);
        if (player is null) return;

        float distanceX = MathF.Floor(player.Position.X) - MathF.Floor(Position.X);
        float distanceY = MathF.Floor(player.Position.Y) - MathF.Floor(Position.Y);

        if (MathF.Abs(distanceX) < ShootRangeX && MathF.Abs(distanceY) < ShootRangeY &&
            player.State < PlayerState.DebugMode)
            State = SolState.Shoot;
    }

    private void UpdateFireballs(float direction)
    {
        for (var i = 0; i < FireballCount; i++)
        {
            SolFireball? fireball = _fireballs[i];
            if (fireball is null || !fireball.IsAlive) continue;

            fireball.HurtPlayers();

            float newAngle = (Angle + AngleStep * i) % MathF.Tau;
            if (newAngle < 0f) newAngle += MathF.Tau;

            float newX = MathG.OscillateX(Position.X, newAngle, OrbitRadius);
            float newY = MathG.OscillateY(Position.Y, newAngle, OrbitRadius);

            fireball.Position = new Vector2(newX, newY);

            ThrowFireball(newAngle, fireball, direction, i);
        }
    }

    private void ThrowFireball(float newAngle, SolFireball fireball, float direction, int index)
    {
        if (State != SolState.Shoot || MathG.GetAngleRaw(newAngle) % ThrowRawAngleDivisor != 0) return;

        fireball.CreateCuller(CullAction.Destroy).Action = CullAction.Destroy;
        fireball.VelocityX = -ThrowSpeed * direction;
        if (fireball.GetParent() == this)
        {
            Node? parent = GetParent();
            if (parent is not null)
                fireball.Reparent(parent);
        }

        fireball.SyncHierarchyLayering();

        _fireballs[index] = null;
        if ((uint)index < (uint)_embeddedFireballs.Length && ReferenceEquals(_embeddedFireballs[index], fireball))
            _embeddedFireballs[index] = null;
    }
}
