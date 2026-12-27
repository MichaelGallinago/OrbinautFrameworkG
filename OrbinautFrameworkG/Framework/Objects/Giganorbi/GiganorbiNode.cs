using Framework.Animations;
using Framework.Camera;
using Framework.Collision;
using Framework.Culling;
using Framework.Player;
using Framework.Rooms;
using Framework.Rooms.StageDirectors;
using Framework.Utilities;
using Godot;

namespace Framework.Objects.Giganorbi;

[Culler(CullAction.Pause)]
[AutoAnimate(0)]
public sealed partial class GiganorbiNode : Enemy
{
    private const int PaletteMapGiganorbi = 99;
    private const int PaletteFlashStep = 2;
    private const int DefeatScoreCombo = 4;
    private const float FacingDeadZoneX = 10f;
    private const float ArenaHalfWidth = 320f;

    private const int InitialBossHp = 8;

    private const int HitInvincibilityFrames = 64;
    private const int HitHurtFrame = 2;

    private const float FlyOutAcceleration = 0.1f;
    private const float OscillationAmplitudeY = 14f;

    private const int FlyInDelayTicks = 80;
    private const float FlyInTargetOffsetY = 260f;
    private const float FlyInVelocityY = 4f;
    private const float FlyInDeceleration = 0.1f;

    private const float RoamMaxSpeed = 2f;
    private const float RoamAcceleration = 0.05f;
    private const float RoamOscillationStep = 3f;
    private const int RoamDuration = 210;

    private const float PrepareMaxSpeed = 3f;
    private const float PrepareOscillationStep = 6f;
    private const float PrepareEdgeOffsetX = 240f;
    private const float PrepareAcceleration = 0.1f;
    private const float PrepareStopThresholdX = 0.25f;

    private const float BounceSpeedHighOrbs = 1.25f;
    private const float BounceSpeedDefault = 2f;
    private const int BounceShakeDuration = 8;

    private readonly GiganorbiOrbRing _orbRing = new();

    private PlayerNode? _bossTarget;
    private float _moveSinePhase;
    private float _oscillationCenterY;
    private Vector2 _spawnScale = Vector2.One;
    private float _velocityX;
    private float _velocityY;

    [Export] private Texture2D _paletteTexture = null!;
    [Export] private AudioStream _hitSound = null!;
    [Export] private AudioStream _bossBgm = null!;
    [Export] private AudioStream _spinChargeSound = null!;
    [Export] private AudioStream _collisionSound = null!;
    [Export] private AudioStream _spinReleaseSound = null!;
    [Export] private PackedScene _defeatedPrefab = null!;
    [Export] private PackedScene _spikePrefab = null!;

    public GiganorbiState State { get; private set; } = GiganorbiState.Wait;
    public int StateTimer { get; set; } = -1;
    public int BossHp { get; set; } = InitialBossHp;
    public int BossInvincibilityFrames { get; set; }
    public int OrbCount => _orbRing.OrbCount;

    public override void _Ready()
    {
        _spawnScale = Scale;

        Visible = false;

        Game game = Game.Current;
        if (!game.Palette.HasEntry(PaletteMapGiganorbi))
            game.Palette.Load(PaletteMapGiganorbi, _paletteTexture);

        StageDirector? director = StageDirector.Current;
        if (director?.PaletteShader is not null)
        {
            Material = StageDirectorPalette.EnsurePaletteMaterial(director.PaletteShader, PaletteMapGiganorbi);
            UseParentMaterial = false;
        }
    }

    public override void ReCreate()
    {
        if (BossInvincibilityFrames > 0 && Game.HasCurrent)
            StopHitFlash();

        Position = SpawnPosition;
        Scale = _spawnScale;
        State = GiganorbiState.Wait;
        StateTimer = -1;
        BossHp = InitialBossHp;
        BossInvincibilityFrames = 0;
        _bossTarget = null;
        _velocityX = 0f;
        _velocityY = 0f;
        _oscillationCenterY = 0f;
        _moveSinePhase = 0f;
        Visible = false;

        _orbRing.Reset();
        Animator.Clear(0);
    }

    public override void EarlyUpdatePost()
    {
        UpdateHealth();
        if (!IsAlive) return;

        UpdateStateMachine();
        if (State != GiganorbiState.Wait)
            _orbRing.Rotate(Position, State, Game.Current.StepScale);
    }

    public void UpdateStateMachine()
    {
        Game game = Game.Current;
        float stepScale = game.StepScale;

        Position = new Vector2(
            Position.X + _velocityX * stepScale,
            Position.Y + _velocityY * stepScale);

        if (game.AdvanceBaseStep && StateTimer >= 0)
            StateTimer++;

        PlayerNode? target = GetBossTarget();
        UpdateFacing(target);

        switch (State)
        {
            case GiganorbiState.Wait:
                UpdateWait(game, target, stepScale);
                break;

            case GiganorbiState.FlyIn:
                UpdateFlyIn(stepScale);
                break;

            case GiganorbiState.Roam:
                UpdateRoam(game, stepScale);
                break;

            case GiganorbiState.Prepare:
                UpdatePrepare(stepScale);
                break;

            case GiganorbiState.Bounce:
                UpdateBounce(game, target, stepScale);
                break;

            case GiganorbiState.FlyOut:
                UpdateFlyOut(stepScale);
                break;
        }
    }

    private PlayerNode? GetBossTarget() => _bossTarget ??= Room.Current.GetPlayer(0);

    private static float GetFacingToward(float currentX, float targetX) => currentX < targetX ? -1f : 1f;

    private void UpdateHealth()
    {
        if (!Visible) return;

        if (BossInvincibilityFrames > 0)
        {
            if (!Game.Current.AdvanceBaseStep || --BossInvincibilityFrames != 0) return;

            Animator.Clear(State == GiganorbiState.Bounce ? 1 : 0);
            StopHitFlash();
            return;
        }

        PlayerNode? player = ReactToPlayers(ReactType.Boss);
        if (player is null) return;

        if (--BossHp > 0)
            StartHitFlash();
        else
            HandleDefeat();
    }

    private void StartHitFlash()
    {
        BossInvincibilityFrames = HitInvincibilityFrames;
        Animator.Clear(HitHurtFrame);
        Game.Current.Audio?.PlaySfx(_hitSound);
        Game.Current.Palette.SetRotation(
            PaletteMapGiganorbi,
            [0],
            1,
            1,
            PaletteFlashStep,
            PaletteFlashStep);
    }

    private static void StopHitFlash() =>
        Game.Current.Palette.StopRotation(PaletteMapGiganorbi, [0], 1);

    private void HandleDefeat()
    {
        _orbRing.DetachAll();

        GetBossTarget()?.AddScore(DefeatScoreCombo);

        GiganorbiDefeated defeated =
            Room.Current.SpawnObject<GiganorbiDefeated>(_defeatedPrefab, Position.X, Position.Y);
        defeated.Scale = new Vector2(Scale.X, Scale.Y);

        Destroy();
    }

    private void UpdateFacing(PlayerNode? target)
    {
        if (target is null || State == GiganorbiState.Prepare) return;

        float playerX = target.Position.X;
        if (Position.X < playerX - FacingDeadZoneX)
            Scale = new Vector2(-1f, 1f);
        else if (Position.X > playerX + FacingDeadZoneX)
            Scale = new Vector2(1f, 1f);
    }

    private void UpdateWait(Game game, PlayerNode? target, float stepScale)
    {
        if (StateTimer == -1)
        {
            TryTriggerEncounter(game, target);
            return;
        }

        if (StateTimer != FlyInDelayTicks) return;

        BeginFlyIn(game, target, stepScale);
    }

    private void TryTriggerEncounter(Game game, PlayerNode? target)
    {
        if (target is null || Position.X > target.Position.X) return;

        StateTimer = 0;
        LockArenaBounds();
        game.Audio?.StopBgm(1f);
    }

    private void LockArenaBounds()
    {
        StageDirector? stage = StageDirector.Current;
        for (var i = 0; i < CullingConstants.ViewCount; i++)
        {
            float left = Position.X - ArenaHalfWidth;
            float right = Position.X + ArenaHalfWidth;
            if (stage is not null)
            {
                stage.LeftBound[i] = left;
                stage.RightBound[i] = right;
            }

            View? view = Room.Current.GetView(i);
            if (view is null || !view.Visible) continue;
            view.Data.LeftBound = left;
            view.Data.RightBound = right;
        }
    }

    private void BeginFlyIn(Game game, PlayerNode? target, float stepScale)
    {
        Visible = true;
        _orbRing.Direction = target is not null ? GetFacingToward(Position.X, MathF.Floor(target.Position.X)) : 1f;
        State = GiganorbiState.FlyIn;
        _orbRing.CreateOrbs(this, _spikePrefab, Position, BossHp);
        Culler?.Action = CullAction.None;

        game.Audio?.PlayBgm(_bossBgm);
        UpdateFlyIn(stepScale);
    }

    private void UpdateFlyIn(float stepScale)
    {
        StageDirector? stage = StageDirector.Current;
        float bottomBound = stage?.GetBottomBound(0) ??
                            Room.Current.GetView()?.Data.BottomBound ?? Room.Current.RoomHeight;
        if (MathF.Floor(Position.Y) < bottomBound - FlyInTargetOffsetY)
        {
            _velocityY = FlyInVelocityY;
            return;
        }

        if (_velocityY != 0f)
        {
            _velocityY = MathG.MoveToward(_velocityY, 0f, FlyInDeceleration * stepScale);
            if (_velocityY != 0f) return;
        }

        _oscillationCenterY = Position.Y;
        State = GiganorbiState.Roam;
        StateTimer = 0;
    }

    private void UpdateRoam(Game game, float stepScale)
    {
        _velocityX = Math.Clamp(_velocityX, -RoamMaxSpeed, RoamMaxSpeed);
        _velocityX -= RoamAcceleration * Scale.X * stepScale;

        OscillateY(RoamOscillationStep);

        if (StateTimer < RoamDuration) return;

        Scale = new Vector2(GetFacingToward(MathF.Floor(Position.X), SpawnPosition.X), 1f);
        _orbRing.Direction = Scale.X;
        State = GiganorbiState.Prepare;
        StateTimer = 0;

        game.Audio?.PlaySfx(_spinChargeSound);
    }

    private void UpdatePrepare(float stepScale)
    {
        _velocityX = Math.Clamp(_velocityX, -PrepareMaxSpeed, PrepareMaxSpeed);
        OscillateY(PrepareOscillationStep);

        if ((Scale.X.IsExactlyEqual(1f) && MathF.Floor(Position.X) > SpawnPosition.X - PrepareEdgeOffsetX) ||
            (Scale.X.IsExactlyEqual(-1f) && MathF.Floor(Position.X) < SpawnPosition.X + PrepareEdgeOffsetX))
        {
            _velocityX -= PrepareAcceleration * Scale.X * stepScale;
            return;
        }

        if (MathF.Abs(_velocityX) >= PrepareStopThresholdX)
        {
            _velocityX += PrepareAcceleration * Scale.X * stepScale;
            return;
        }

        State = GiganorbiState.Bounce;
        StateTimer = 0;
        _velocityX = (_orbRing.IsHighOrbCount ? BounceSpeedHighOrbs : BounceSpeedDefault) * Scale.X;
        Animator.Clear(1);
    }

    private void UpdateBounce(Game game, PlayerNode? target, float stepScale)
    {
        if (target is not null)
            Scale = new Vector2(GetFacingToward(MathF.Floor(Position.X), MathF.Floor(target.Position.X)), 1f);
        _orbRing.Direction = Scale.X * -1f;

        if (_orbRing.HasOnlyLastOrbRemaining)
        {
            State = GiganorbiState.FlyOut;
            StateTimer = 0;
            _velocityY = 0f;
            return;
        }

        _velocityY += Game.GlobalGravity * stepScale;
        if (_velocityY < 0f) return;

        TileQuery? query = Room.Current.TileQuery;
        if (query is null) return;

        Rect2 bounds = GetBoundingBox();
        float floorDistance = query.CheckVertical(Position.X, bounds.End.Y - 1f, 1);

        if (floorDistance is TileQuery.OutOfRangeDistance or >= 0f) return;

        Position = new Vector2(Position.X, Position.Y + floorDistance);
        _velocityY *= -1f;

        target?.ViewDataReference?.ShakeTimer = BounceShakeDuration;

        game.Audio?.PlaySfx(_collisionSound);
        game.Audio?.PlaySfx(_spinReleaseSound);

        _orbRing.LaunchNext(Position, target);
    }

    private void UpdateFlyOut(float stepScale)
    {
        if (MathF.Floor(Position.Y) > SpawnPosition.Y)
        {
            _velocityY -= FlyOutAcceleration * stepScale;
            return;
        }

        _orbRing.DestroyRemaining();

        Animator.Clear(0);
        Scale = new Vector2(GetFacingToward(MathF.Floor(Position.X), SpawnPosition.X), 1f);
        Position = new Vector2(Position.X, SpawnPosition.Y);
        State = GiganorbiState.FlyIn;
        StateTimer = 0;
        _velocityX = 0f;
        _velocityY = 0f;
        _moveSinePhase = 0f;
        _orbRing.Direction = Scale.X;

        _orbRing.CreateOrbs(this, _spikePrefab, Position, BossHp);
    }

    private void OscillateY(float step)
    {
        _moveSinePhase += step * MathG.DegreesToRadians * Game.Current.StepScale;
        if (_moveSinePhase > MathF.Tau)
            _moveSinePhase -= MathF.Tau;

        float angle = _moveSinePhase + MathG.QuarterCircle;
        float positionY = MathG.OscillateY(_oscillationCenterY, angle, OscillationAmplitudeY);
        Position = new Vector2(Position.X, positionY);
    }
}
