using System.Runtime.CompilerServices;
using Framework.Animations;
using Framework.Camera;
using Framework.Collision;
using Framework.Core;
using Framework.GameObjects;
using Framework.Input;
using Framework.Player.Abilities;
using Framework.Player.Animation;
using Framework.Player.Collision;
using Framework.Player.Cpu;
using Framework.Player.Debug;
using Framework.Player.Effects;
using Framework.Player.Enums;
using Framework.Player.Movement;
using Framework.Rooms;
using Framework.Rooms.StageDirectors;
using Framework.Utilities;
using Godot;

namespace Framework.Player;

[GameObject(GameState.StopObjects)]
public sealed partial class PlayerNode : Node2D
{
    public const float ParameterGravityDefault = Game.GlobalGravity;
    public const float ParameterGravityUnderwater = 0.0625f;
    public const float ParameterGravityTailsUp = -0.125f;
    public const float ParameterGravityTailsDown = 0.03125f;
    public const float ParameterSkidSpeedThreshold = 4f;
    public const int AirTimerDefault = 1800;
    public const int CameraViewTimerDefault = 120;
    public const int ParameterDropDashCharge = 22;
    public const int ParameterRecordLength = 32;
    public const int ParameterCpuDelay = 16;
    public const int ReplayKeyCount = 9;
    private const int DuckHitboxKnucklesFrames = 6;
    private const int DuckHitboxDefaultFrames = 4;
    private const float DrawBoundsMultiplier = 4f;

    private Vector2 _cachedScale = Vector2.One;
    private bool _scaleInitialized;

    public bool Initialized { get; set; }
    public float PreviousVelocityX { get; set; }
    public float PreviousVelocityY { get; set; }
    public bool WallClampedX { get; set; }
    public bool WallClampedY { get; set; }

    public int LastPaletteDuration { get; set; } = -1;
    public int LastPaletteLoop { get; set; } = -1;
    public int LastPaletteLast { get; set; } = -1;
    public int LastPaletteColour { get; set; } = -1;

    /// <summary>
    ///     Active character type. Changing this clears <see cref="AnimationData" /> if it does not match the new character.
    /// </summary>
    public PlayerCharacter PlayerType
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            if (AnimationData is not null && !PlayerAnimator.MatchesCharacter(AnimationData, value))
                AnimationData = null;
        }
    }

    public PlayerReplay Replay { get; } = new();
    public PlayerHitbox Hitbox { get; } = new();
    public PlayerCarryState Carry { get; } = new();
    public PlayerCpuState Cpu { get; } = new();
    public PlayerScore Score { get; } = new();
    public PlayerDebugState DebugState { get; } = new();

    public int PlayerIndex { get; set; }
    public int BaseZIndex { get; set; }

    public float RadiusXNormal => Hitbox.RadiusXNormal;
    public float RadiusYNormal => Hitbox.RadiusYNormal;
    public float RadiusXSpin => Hitbox.RadiusXSpin;
    public float RadiusYSpin => Hitbox.RadiusYSpin;

    public int[] PaletteSlots { get; set; } = [];

    public float RadiusX
    {
        get => Hitbox.RadiusX;
        set => Hitbox.RadiusX = value;
    }

    public float RadiusY
    {
        get => Hitbox.RadiusY;
        set => Hitbox.RadiusY = value;
    }

    public float RadiusWall => Hitbox.RadiusWall;

    public bool IsGrounded { get; set; }
    public bool IsJumping { get; set; }
    public bool IsUnderwater { get; set; }
    public bool IsForcedRoll { get; set; }
    public bool AirLockFlag { get; set; }
    public DeathState DeathState { get; set; }
    public bool StickToConvex { get; set; }
    public bool RunOnWater { get; set; }
    public IGameObject? OnObject { get; set; }

    public PlayerMask Mask => Hitbox.Mask;
    public PlayerMask ExtraMask => Hitbox.ExtraMask;

    public bool InteractFlag { get; set; }
    public bool StepDisabled { get; set; }
    public bool IsAutonomous => State is PlayerState.Default or PlayerState.Hurt;

    public float VelocityX { get; set; }
    public float VelocityY { get; set; }
    public float Speed { get; set; }

    /// <summary>
    ///     Gets the number of 60 Hz base steps advanced by a single physics tick. Movement increments are expressed in
    ///     base steps and scale by this value; positions are integrated with the previous and current velocities.
    /// </summary>
    public float StepScale { get; set; } = 1f;

    /// <summary>
    ///     Gets the horizontal distance the next position advance covers with the current velocity.
    /// </summary>
    public float VelocityDeltaX => MathG.StepDelta(PreviousVelocityX, VelocityX, StepScale);

    /// <summary>
    ///     Gets the vertical distance the next position advance covers with the current velocity.
    /// </summary>
    public float VelocityDeltaY => IsGrounded
        ? MathG.StepDelta(PreviousVelocityY, VelocityY, StepScale)
        : MathG.StepDeltaLagging(VelocityY, VelocityY + Gravity * StepScale, StepScale);

    public float Angle { get; set; }
    public int FloorAngleSide { get; set; }
    public float Gravity { get; set; }
    public float GlideAcceleration { get; set; }
    public float ClimbAcceleration { get; set; }
    public float Acceleration { get; set; }
    public float AirAcceleration { get; set; }
    public float Deceleration { get; set; }
    public float RollDeceleration { get; set; }
    public float Friction { get; set; }
    public float RollFriction { get; set; }
    public float TopSpeed { get; set; }
    public float JumpMinVelocity { get; set; }
    public float JumpVelocity { get; set; }

    public int GroundLockTimer { get; set; }
    public int SuperTimer { get; set; }
    public int CameraViewTimer { get; set; }
    public int AirTimer { get; set; }
    public int InvincibilityFrames { get; set; }
    public int ItemSpeedTimer { get; set; }
    public int ItemInvincibilityTimer { get; set; }
    public int RestartTimer { get; set; }

    public int ScoreCombo
    {
        get => Score.Combo;
        set => Score.Combo = value;
    }

    public int[] ScoreValues => PlayerScore.Values;

    public PlayerAction Action { get; set; }
    public GlideState GlideState { get; set; }
    public ClimbState ClimbState { get; set; }

    public float SpinDashCharge { get; set; }
    public float SpinDashPitch { get; set; }
    public float DashVelocity { get; set; }
    public int DropDashCharge { get; set; }
    public int FlightTimer { get; set; }
    public int AscendTimer { get; set; }
    public int GlideValue { get; set; }
    public float GlideAngle { get; set; }
    public int ClimbValue { get; set; }
    public int DuckTimer { get; set; }
    public int HammerDashTimer { get; set; }
    public int SkidTimer { get; set; }
    public int TransformTimer { get; set; }
    public float PreviousX { get; set; }
    public float PreviousY { get; set; }

    public IGameObject? CarryTarget
    {
        get => Carry.Target;
        set => Carry.Target = value;
    }

    public int CarryCooldown
    {
        get => Carry.Cooldown;
        set => Carry.Cooldown = value;
    }

    public float CarryTargetX
    {
        get => Carry.TargetX;
        set => Carry.TargetX = value;
    }

    public float CarryTargetY
    {
        get => Carry.TargetY;
        set => Carry.TargetY = value;
    }

    public IGameObject? CpuTarget
    {
        get => Cpu.Target;
        set => Cpu.Target = value;
    }

    public Tails? Tails { get; set; }
    public Shield? Shield { get; set; }
    public DoubleSpin? DoubleSpin { get; set; }
    public DoubleSpin? PreCreatedDoubleSpin { get; set; }

    public CpuState CpuState
    {
        get => Cpu.State;
        set => Cpu.State = value;
    }

    public bool IsCpu
    {
        get => Cpu.IsCpu;
        set => Cpu.IsCpu = value;
    }

    public int CpuTimerRespawn
    {
        get => Cpu.TimerRespawn;
        set => Cpu.TimerRespawn = value;
    }

    public int CpuControlTimer
    {
        get => Cpu.ControlTimer;
        set => Cpu.ControlTimer = value;
    }

    public bool CpuAutoJump
    {
        get => Cpu.AutoJump;
        set => Cpu.AutoJump = value;
    }

    public bool InputLockControl { get; set; }
    public InputFrame InputPress { get; set; }
    public InputFrame InputDown { get; set; }
    public CollisionLayer SecondaryLayer { get; set; } = CollisionLayer.PathA;
    public ShieldState ShieldState { get; set; }
    public int Facing { get; set; } = 1;
    public PlayerAnimation Animation { get; set; }
    public float VisualAngle { get; set; }
    public IGameObject? SetPushAnimationBy { get; set; }
    public PlayerReplay.RecordHistory RecordedData => Replay.RecordedData;
    public int RecordedDataLength => Replay.RecordedDataLength;

    public int[][]? ReplayData
    {
        get => Replay.ReplayData;
        set => Replay.ReplayData = value;
    }

    public int[] ReplayButtonTimer => Replay.ReplayButtonTimer;
    public int[] ReplayButtonState => Replay.ReplayButtonState;

    public ViewData? ViewDataReference { get; set; }
    public TileQuery? TileQuery { get; set; }

    public int ImageNumber
    {
        get
        {
            Animator? animator = Animator;
            SpriteFrames? frames = animator?.Frames;
            return frames?.GetFrameCount(Animator.DefaultAnimationName) ?? 0;
        }
    }

    public int ImageIndex => Animator?.Frame ?? 0;

    public bool IsDuckHitboxActive => IsOnLastFrame || (PlayerType == PlayerCharacter.Knuckles
        ? DuckTimer >= DuckHitboxKnucklesFrames
        : DuckTimer >= DuckHitboxDefaultFrames);

    public bool IsInteractable => State is PlayerState.Default or PlayerState.Hurt or PlayerState.Manual;
    public bool IsControlDisabled => State >= PlayerState.DebugMode;
    public PlayerState State { get; set; }

    public float AppliedSpriteRotation { get; set; } = float.NaN;

    private bool IsOnLastFrame
    {
        get
        {
            Animator? animator = Animator;
            if (animator?.Frames is null) return true;
            return animator.Frame == animator.Frames.GetFrameCount(Animator.DefaultAnimationName) - 1;
        }
    }

    [Export] public AnimatedSprite2D? Sprite { get; set; }
    [Export] public Sprite2D DebugSprite { get; set; } = null!;
    [Export] public PlayerAnimationData? AnimationData { get; set; }
    [Export] public PlayerSoundData Sounds { get; set; } = null!;

    [ExportGroup("Prefabs")] [Export] public PackedScene DoubleSpinPrefab { get; set; } = null!;

    [Export] public PackedScene SpinDashDustPrefab { get; set; } = null!;
    [Export] public PackedScene SkidDustPrefab { get; set; } = null!;
    [Export] public PackedScene DropDashDustPrefab { get; set; } = null!;
    [Export] public PackedScene ShieldSparklePrefab { get; set; } = null!;
    [Export] public PackedScene SuperStarPrefab { get; set; } = null!;
    [Export] public PackedScene BubblesPrefab { get; set; } = null!;
    [Export] public PackedScene WaterFlashPrefab { get; set; } = null!;
    [Export] public PackedScene WaterSplashPrefab { get; set; } = null!;
    [Export] public PackedScene ShieldPrefab { get; set; } = null!;
    [Export] public PackedScene TailsPrefab { get; set; } = null!;
    [Export] public PackedScene GameOverPrefab { get; set; } = null!;

    public new Vector2 Scale
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _scaleInitialized ? _cachedScale : base.Scale;
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        set
        {
            if (_scaleInitialized && _cachedScale == value) return;
            _cachedScale = value;
            _scaleInitialized = true;
            base.Scale = value;
        }
    }

    public Animator CreateAnimator()
    {
        if (Animator is not null) return Animator;
        if (Sprite is null)
            throw new InvalidOperationException("PlayerNode requires an exported Sprite node.");

        return Animator = new Animator(Sprite);
    }

    public bool IsDrawn() =>
        Visible && GameObjectCore.IsDrawn(
            Position, new Vector2(RadiusXNormal * DrawBoundsMultiplier, RadiusYNormal * DrawBoundsMultiplier));

    public void EarlyUpdatePost() => BeginStep(Game.Current);

    public void LateUpdatePre()
    {
        if (State != PlayerState.Death)
            PlayerCamera.Update(this);
    }

    public void LateUpdatePost()
    {
        if (State == PlayerState.DebugMode)
            PlayerDebugMode.Draw(this);
    }

    public void ReCreate() => Initialize();

    public override void _EnterTree()
    {
        EnterTreeCore();
        if (StageDirector.PlayerPaletteMaterial is not null)
        {
            Material = StageDirector.PlayerPaletteMaterial;
            UseParentMaterial = false;
        }

        Initialize();
    }

    public override void _ExitTree()
    {
        if (Room.HasCurrent)
            Room.Current.UnregisterPlayer(this);
        if (PreCreatedDoubleSpin is not null && IsInstanceValid(PreCreatedDoubleSpin))
        {
            PreCreatedDoubleSpin.ReturnToPool = null;
            PreCreatedDoubleSpin.QueueFree();
            PreCreatedDoubleSpin = null;
        }

        ExitTreeCore();
    }

    /// <summary>
    ///     Gets the cached world-space collision bounding box for the player.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void GetCollisionBounds(bool useExtraMask, out int left, out int top, out int right, out int bottom) =>
        Hitbox.GetCollisionBounds(Position, Facing, useExtraMask, out left, out top, out right, out bottom);

    public void Initialize() => PlayerInitializer.Initialize(this);
    public void UpdateParameters() => PlayerParameters.Update(this);
    public void UpdateInput() => Replay.UpdateInput(this);

    public bool InputPressActionAny() =>
        InputPress.IsPressed(InputAction.Action1) ||
        InputPress.IsPressed(InputAction.Action2) ||
        InputPress.IsPressed(InputAction.Action3);

    public bool InputDownActionAny() =>
        InputDown.IsDown(InputAction.Action1) ||
        InputDown.IsDown(InputAction.Action2) ||
        InputDown.IsDown(InputAction.Action3);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void UpdateHitbox(Game? game = null) => Hitbox.UpdateHitbox(this, game);

    public bool IsExtraHitboxActive() => Hitbox.IsExtraHitboxActive();
    public void UpdateAnimation() => PlayerAnimator.Update(this);

    /// <summary>
    ///     Gets the valid angle interval (Low, High) where the player rotates according to ground inclination.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static (float Low, float High) GetRotationBounds() => PlayerAnimator.GetRotationBounds();

    public void SetVictoryPose()
    {
        if (Animation == PlayerAnimation.ActClear) return;

        Position = new Vector2(Position.X, Position.Y - (RadiusYNormal - RadiusY));
        VelocityX = 0;
        VelocityY = 0;
        State = PlayerState.Manual;
        Animation = PlayerAnimation.ActClear;

        ResetSubstate();
        IsGrounded = true;
    }

    public bool IsTrueGlide() => Action == PlayerAction.Glide && GlideState != GlideState.Fall;
    public void ResetSubstate() => PlayerInitializer.ResetSubstate(this);
    public void ResetGravity() => PlayerPhysics.ResetGravity(this);
    public void Roll() => PlayerPhysics.Roll(this);
    public void RollStart() => PlayerPhysics.RollStart(this);
    public bool PlayerLevelBound() => PlayerPhysics.PlayerLevelBound(this);
    public void UpdatePosition() => PlayerPhysics.UpdatePosition(this);

    /// <summary>
    ///     Sets the horizontal velocity so that the next position advance covers the requested distance.
    /// </summary>
    public void SetVelocityDeltaX(float distance) => PlayerPhysics.SetVelocityDeltaX(this, distance);

    /// <summary>
    ///     Sets the vertical velocity so that the next position advance covers the requested distance.
    /// </summary>
    public void SetVelocityDeltaY(float distance) => PlayerPhysics.SetVelocityDeltaY(this, distance);

    public void Land() => PlayerPhysics.Land(this);
    public void ClearSolidPushBy(IGameObject instance) => PlayerPhysics.ClearSolidPushBy(this, instance);
    public bool ReleaseFromSolid(IGameObject instance) => PlayerPhysics.ReleaseFromSolid(this, instance);
    public void ReleaseGlide(int frame) => PlayerPhysics.ReleaseGlide(this, frame);
    public void SetCameraDelay(int delay) => PlayerCamera.SetDelay(this, delay);
    public void SetVelocity() => PlayerPhysics.SetVelocity(this);

    public void PlayTailsSound() => PlayerFlight.PlayTailsSound(this);
    public void ClearCarry() => Carry.Clear();
    public void FreeCarryTarget() => Carry.FreeTarget();
    public void ResetCarryFlags() => Carry.ResetFlags();
    public void Respawn() => PlayerInitializer.Respawn(this);

    public bool IsInvincible() =>
        InvincibilityFrames > 0 || ItemInvincibilityTimer > 0 || SuperTimer > 0 ||
        ShieldState == ShieldState.DoubleSpin;

    public void Hurt(IGameObject hazard, AudioStream? sound = null) => PlayerDamage.Hurt(this, hazard, sound);
    public void AddScore(int scoreCombo) => PlayerScore.AddScore(scoreCombo);
    public void Kill(AudioStream? sound = null) => PlayerDamage.Kill(this, sound);
    public void RestartBgm(AudioStream? defaultBgm = null) => PlayerStatus.RestartBgm(this, defaultBgm);
    public void RecordData(int insertPosition) => Replay.RecordData(this, insertPosition, InputPress);
    public void RecordStepData() => Replay.RecordStepData(this);

    public void BeginStep(Game? game = null) => PlayerStep.BeginStep(this, game);

    public readonly record struct PlayerRecord(
        InputFrame Press,
        InputFrame Down,
        int X,
        int Y,
        IGameObject? SetPushAnimationBy,
        int Facing);
}
