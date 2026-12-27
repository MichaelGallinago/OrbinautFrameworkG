using Framework.Player;
using Framework.Rooms;
using Framework.Utilities;
using Godot;

namespace Framework.Objects.Giganorbi;

/// <summary>
///     Manages the ring of orbiting <see cref="GiganorbiSpike" /> projectiles for <see cref="GiganorbiNode" />.
/// </summary>
public sealed class GiganorbiOrbRing
{
    private const int MaxOrbCount = 6;
    private const int InitialOrbCount = 4;
    private const int EnrageHpThreshold = 4;
    private const float LaunchOrbMinSpeed = 6f;
    private const float LaunchOrbSpeedJitter = 2f;
    private const float OrbPhaseIncrement = 0.025f;
    private const float OrbMaxSpeedHighOrbs = 0.85f;
    private const float OrbSpeedFastMultiplier = 2f;
    private const float OrbSpinAcceleration = 0.05f;
    private const float OrbBaseMultiplier = 12f;
    private const float OrbSmoothingRate = 0.1f;
    private const float OrbBaseRadiusX = 64f;
    private const float OrbBaseRadiusY = 48f;
    private const int LaunchedOrbZIndex = -50;

    private readonly GiganorbiSpike?[] _orbs = new GiganorbiSpike?[MaxOrbCount];

    private float _angle;
    private float _angleStep;
    private float _sineMultiplier;
    private float _sinePhase;
    private float _spinSpeed = 1f;

    public int OrbCount { get; private set; } = InitialOrbCount;
    public int OrbsThrown { get; private set; }
    public float Direction { get; set; }
    public bool HasOnlyLastOrbRemaining => OrbsThrown == OrbCount - 1;
    public bool IsHighOrbCount => OrbCount > InitialOrbCount;

    public void Reset()
    {
        Direction = 0f;
        OrbCount = InitialOrbCount;
        OrbsThrown = 0;
        _sinePhase = 0f;
        _sineMultiplier = 0f;
        _spinSpeed = 1f;
        _angle = 0f;
        _angleStep = 0f;

        for (var i = 0; i < MaxOrbCount; i++)
        {
            if (_orbs[i] is { IsAlive: true } orb)
                orb.Destroy();
            _orbs[i] = null;
        }
    }

    public void DetachAll()
    {
        for (var i = 0; i < OrbCount; i++)
        {
            GiganorbiSpike? orb = _orbs[i];
            if (orb is null) continue;

            orb.ParentBoss = null;
            _orbs[i] = null;
        }
    }

    public void DestroyRemaining()
    {
        if (OrbsThrown < OrbCount)
        {
            GiganorbiSpike? remainingOrb = _orbs[OrbsThrown];
            if (remainingOrb is not null)
            {
                remainingOrb.Destroy();
                _orbs[OrbsThrown] = null;
            }
        }

        OrbsThrown = 0;
    }

    public void CreateOrbs(GiganorbiNode boss, PackedScene spikePrefab, Vector2 position, int bossHp)
    {
        if (bossHp <= EnrageHpThreshold)
            OrbCount = MaxOrbCount;

        _angleStep = MathF.Tau / OrbCount;

        for (var i = 0; i < OrbCount; i++)
        {
            GiganorbiSpike orb = Room.Current.SpawnObject<GiganorbiSpike>(spikePrefab, position.X, position.Y);
            orb.ParentBoss = boss;
            _orbs[i] = orb;
        }
    }

    public void Rotate(Vector2 center, GiganorbiState state, float stepScale)
    {
        _sinePhase += OrbPhaseIncrement * stepScale;
        _angle = (_angle + MathG.AngleIncrement * _spinSpeed * stepScale) % MathF.Tau;
        if (_angle < 0f)
            _angle += MathF.Tau;

        float maxSpeed = IsHighOrbCount ? OrbMaxSpeedHighOrbs : 1f;
        if (state is GiganorbiState.Prepare or GiganorbiState.Bounce)
            maxSpeed *= OrbSpeedFastMultiplier;

        _spinSpeed = Math.Clamp(_spinSpeed + OrbSpinAcceleration * Direction * stepScale, -maxSpeed, maxSpeed);
        float targetMultiplier = state == GiganorbiState.Bounce ? 0f : OrbBaseMultiplier;
        float smoothing = stepScale.IsExactlyEqual(1f)
            ? OrbSmoothingRate
            : 1f - MathG.Pow(1f - OrbSmoothingRate, stepScale);
        _sineMultiplier += (targetMultiplier - _sineMultiplier) * smoothing;

        float cosineValue = MathG.Cos(_sinePhase);
        float orbitRadiusX = OrbBaseRadiusX + cosineValue * _sineMultiplier;
        float orbitRadiusY = OrbBaseRadiusY - cosineValue * _sineMultiplier;

        for (var i = 0; i < OrbCount; i++)
        {
            if (_orbs[i] is not { IsAlive: true } orb) continue;

            float newAngle = _angle + _angleStep * i;
            orb.Position = new Vector2(
                MathG.OscillateX(center.X, newAngle, orbitRadiusX),
                MathG.OscillateY(center.Y, newAngle, orbitRadiusY));
        }
    }

    public void LaunchNext(Vector2 bossPosition, PlayerNode? target)
    {
        GiganorbiSpike? launchedOrb = _orbs[OrbsThrown];
        if (launchedOrb is not null && launchedOrb.IsAlive)
        {
            float targetX = target?.Position.X ?? bossPosition.X;
            float targetY = target?.Position.Y ?? bossPosition.Y;
            float angleRadians = MathG.Atan2(targetY - launchedOrb.Position.Y, targetX - launchedOrb.Position.X);
            float speed = LaunchOrbMinSpeed + GameRandom.NextSingle() * LaunchOrbSpeedJitter;

            launchedOrb.VelocityX = MathG.Cos(angleRadians) * speed;
            launchedOrb.VelocityY = MathG.Sin(angleRadians) * speed;
            launchedOrb.ParentBoss = null;
            launchedOrb.State = GiganspikeState.Launched;
            launchedOrb.ZAsRelative = false;
            launchedOrb.ZIndex = LaunchedOrbZIndex;
            launchedOrb.Visible = true;
            launchedOrb.Animator.Clear(0);
        }

        _orbs[OrbsThrown] = null;
        OrbsThrown++;
    }
}
