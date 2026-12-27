using Framework.Camera;
using Framework.Collision;
using Framework.Core;
using Framework.Culling;
using Framework.Network;
using Framework.Player.Debug;
using Framework.Player.Effects;
using Framework.Player.Enums;
using Framework.Rooms;
using Framework.Rooms.StageDirectors;
using Godot;

namespace Framework.Player;

/// <summary>
///     Handles player spawning initialisation, state reset, substate clearing, respawning, and stage placement.
/// </summary>
public static class PlayerInitializer
{
    public const int PriorityZIndex = -50;

    private const int BaseZPriority = 20;
    private const float FloorSnapMaxDistance = 14f;
    private const float CameraCenterOffsetY = 16f;
    private const float CpuSpawnOffsetX = -16f;
    private const float CpuRespawnX = 127f;

    private static readonly int[] SonicPaletteSlots = [0, 1, 2, 3];
    private static readonly int[] TailsPaletteSlots = [4, 5, 6];
    private static readonly int[] KnucklesPaletteSlots = [7, 8, 9];
    private static readonly int[] AmyPaletteSlots = [10, 11, 12];

    public static void Initialize(PlayerNode player)
    {
        Game game = Game.Current;

        player.MaxAllowedGameState = GameState.StopObjects;
        player.CreateAnimator();

        bool isRespawned = player.Initialized;
        if (!isRespawned)
            InitializeFirstSpawn(player, game);
        else
            game.Session.SetPlayerShield(player.PlayerIndex, ShieldType.None);

        ResetState(player);
        PlacePlayerInStage(player, game);
        player.Replay.FillRecords(player);

        SpawnCompanions(player, game);
        InitializeCamera(player, isRespawned);
        SpawnAdditionalPlayers(player, game, isRespawned);

        player.ZAsRelative = true;
        player.ZIndex = player.BaseZIndex;
        player.UpdateAnimation();
        player.UpdateHitbox();
        player.Initialized = true;
    }

    public static void ResetSubstate(PlayerNode player)
    {
        switch (player.Action)
        {
            case PlayerAction.Dash:
                Game.Current.Audio?.StopSfx(player.Sounds.DashCharge);
                break;

            case PlayerAction.Flight:
                Game.Current.Audio?.StopSfx(player.Sounds.Flight);
                Game.Current.Audio?.StopSfx(player.Sounds.Flight2);
                break;
        }

        player.Action = PlayerAction.None;
        player.ShieldState = ShieldState.None;
        player.SetPushAnimationBy = null;
        player.OnObject = null;
        player.IsJumping = false;
        player.IsGrounded = false;
        player.IsForcedRoll = false;
        player.AirLockFlag = false;
        player.GroundLockTimer = 0;
        player.VisualAngle = 0f;
        player.RadiusX = player.RadiusXNormal;
        player.RadiusY = player.RadiusYNormal;
        player.ClearCarry();
        player.ResetGravity();
    }

    public static void Respawn(PlayerNode player)
    {
        Initialize(player);

        if (player.IsCpu || (!LanSession.IsActive && player.PlayerIndex > 0))
        {
            player.Position = new Vector2(CpuRespawnX, 0);
            player.Visible = false;
            player.ZAsRelative = false;
            player.ZIndex = PriorityZIndex - player.PlayerIndex;
            player.CpuState = CpuState.RespawnInit;
            player.State = PlayerState.ManualNoInteract;
            player.IsGrounded = false;
        }
        else
        {
            player.ViewDataReference?.AllowUpdates = true;
            player.State = PlayerState.Respawn;
        }
    }

    private static void InitializeFirstSpawn(PlayerNode player, Game game)
    {
        player.PlayerIndex = Room.HasCurrent ? Room.Current.PlayerCount : 0;
        player.BaseZIndex = -(BaseZPriority + player.PlayerIndex);
        if (Room.HasCurrent)
            Room.Current.RegisterPlayer(player);

        if (player.PreCreatedDoubleSpin is null && Room.HasCurrent)
        {
            DoubleSpin spin = Room.Current.SpawnObject<DoubleSpin>(player.DoubleSpinPrefab, player.Position.X,
                player.Position.Y);
            spin.Player = player;
            spin.Visible = false;
            spin.IsAlive = false;
            spin.DeactivateSelf();
            Room.Current.UnregisterObject(spin);
            spin.ReturnToPool = _ =>
            {
                spin.IsAlive = false;
                if (Room.HasCurrent)
                    Room.Current.UnregisterObject(spin);
                spin.DeactivateSelf();
                spin.Visible = false;
            };
            player.PreCreatedDoubleSpin = spin;
        }

        if (game.Audio is null) return;
        game.Audio.WarmupSfx(player.Sounds.Jump);
        game.Audio.WarmupSfx(player.Sounds.Roll);
        game.Audio.WarmupSfx(player.Sounds.Land);
        game.Audio.WarmupSfx(player.Sounds.Skid);
        game.Audio.WarmupSfx(player.Sounds.SpinRelease);
    }

    private static void ResetState(PlayerNode player)
    {
        player.Hitbox.Initialize(player.PlayerType);
        player.PaletteSlots = player.PlayerType switch
        {
            PlayerCharacter.Tails => TailsPaletteSlots,
            PlayerCharacter.Knuckles => KnucklesPaletteSlots,
            PlayerCharacter.Amy => AmyPaletteSlots,
            _ => SonicPaletteSlots
        };
        player.LastPaletteDuration = -1;
        player.LastPaletteLoop = -1;
        player.LastPaletteLast = -1;
        player.LastPaletteColour = -1;

        player.State = PlayerState.Default;
        player.IsGrounded = true;
        player.IsJumping = false;
        player.IsUnderwater = false;
        player.IsForcedRoll = false;
        player.AirLockFlag = false;
        player.DeathState = DeathState.Wait;
        player.StickToConvex = false;
        player.RunOnWater = false;
        player.OnObject = null;
        player.InteractFlag = true;

        player.VelocityX = 0;
        player.VelocityY = 0;
        player.Speed = 0;
        player.Angle = 0;
        player.FloorAngleSide = 0;
        player.Gravity = PlayerNode.ParameterGravityDefault;

        player.GlideAcceleration = 0;
        player.ClimbAcceleration = 0;
        player.Acceleration = 0;
        player.AirAcceleration = 0;
        player.Deceleration = 0;
        player.RollDeceleration = 0;
        player.Friction = 0;
        player.RollFriction = 0;
        player.TopSpeed = 0;
        player.JumpMinVelocity = 0;
        player.JumpVelocity = 0;

        player.GroundLockTimer = 0;
        player.SuperTimer = 0;
        player.CameraViewTimer = PlayerNode.CameraViewTimerDefault;
        player.AirTimer = PlayerNode.AirTimerDefault;
        player.InvincibilityFrames = 0;
        player.ItemSpeedTimer = 0;
        player.ItemInvincibilityTimer = 0;
        player.RestartTimer = 0;

        player.Score.Reset();
        player.Action = PlayerAction.None;
        player.GlideState = GlideState.Air;
        player.ClimbState = ClimbState.Normal;

        player.SpinDashCharge = 0;
        player.SpinDashPitch = 0;
        player.DashVelocity = 0;
        player.DropDashCharge = 0;
        player.FlightTimer = 0;
        player.AscendTimer = 0;
        player.GlideValue = 0;
        player.GlideAngle = 0;
        player.ClimbValue = 0;
        player.DuckTimer = 0;
        player.HammerDashTimer = 0;
        player.SkidTimer = 0;
        player.TransformTimer = 0;

        player.Carry.Reset();
        player.Cpu.Reset();

        player.InputLockControl = false;
        player.InputPress = default;
        player.InputDown = default;

        player.SecondaryLayer = CollisionLayer.PathA;
        player.ShieldState = ShieldState.None;
        player.Facing = 1;
        player.Animation = PlayerAnimation.Idle;
        player.VisualAngle = 0;
        player.SetPushAnimationBy = null;

        player.Replay.Reset(player.PlayerIndex, Room.PlayerMaxCount, PlayerNode.ParameterCpuDelay);
        PlayerDebugMode.Initialize(player);

        player.Rotation = 0;
        player.AppliedSpriteRotation = float.NaN;
        player.Modulate = Colors.White;
    }

    private static void PlacePlayerInStage(PlayerNode player, Game game)
    {
        TileQuery? tileQuery = Room.HasCurrent ? Room.Current.TileQuery : null;
        player.TileQuery = tileQuery;

        Vector2? entryPosition = game.GiantRings.EntryPosition;
        if (entryPosition.HasValue)
        {
            player.Position = entryPosition.Value;
            player.IsGrounded = false;
            return;
        }

        CheckpointData? checkpoint = game.Session.Checkpoint;
        if (checkpoint is not null)
        {
            player.Position = new Vector2(checkpoint.Value.X, checkpoint.Value.Y);
        }
        else
        {
            Vector2 position = player.Position;
            position.Y -= player.RadiusY;
            player.Position = position;
        }

        if (tileQuery is not null)
        {
            float floorDistance = tileQuery.CheckTwoVertical(
                player.Position.X - player.RadiusX,
                player.Position.Y + player.RadiusY - 1,
                player.Position.X + player.RadiusX - 1,
                player.Position.Y + player.RadiusY - 1,
                1,
                player.SecondaryLayer);

            if (floorDistance < FloorSnapMaxDistance)
            {
                Vector2 position = player.Position;
                position.Y += floorDistance;
                player.Position = position;
            }
        }
    }

    private static void SpawnCompanions(PlayerNode player, Game game)
    {
        if (!Room.HasCurrent) return;

        if (game.Session.GetPlayerShield(player.PlayerIndex) != ShieldType.None)
        {
            Shield shield = Room.Current.SpawnObject<Shield>(player.ShieldPrefab, player.Position.X, player.Position.Y);
            shield.Attach(player);
        }

        if (player.PlayerType != PlayerCharacter.Tails) return;

        Tails? tails = player.Tails;
        if (tails is not null)
        {
            tails.Player = null;
            tails.Destroy();
        }

        player.Tails = Room.Current.SpawnObject<Tails>(player.TailsPrefab, player.Position.X, player.Position.Y,
            player.BaseZIndex - 1);
        player.Tails.Player = player;
    }

    private static void InitializeCamera(PlayerNode player, bool isRespawned)
    {
        int screenIndex = Math.Min(player.PlayerIndex, CullingConstants.ViewCount - 1);
        View? referenceView = Room.HasCurrent ? Room.Current.GetView() : null;

        if (player.PlayerIndex > 0 && Room.HasCurrent)
        {
            View? screenView = Room.Current.GetView(screenIndex);
            if (screenView is not null && screenView.Visible)
                referenceView = screenView;
        }

        player.ViewDataReference = referenceView?.Data;

        if (isRespawned || referenceView is null || referenceView.Data.Index != player.PlayerIndex) return;
        referenceView.Data.RawX = MathF.Floor(player.Position.X) - (referenceView.Width >> 1);
        referenceView.Data.RawY = MathF.Floor(player.Position.Y) - (referenceView.Height >> 1) + CameraCenterOffsetY;
        referenceView.SetCameraPosition();
    }

    private static void SpawnAdditionalPlayers(PlayerNode player, Game game, bool isRespawned)
    {
        if (isRespawned || player.PlayerIndex != 0 || !Room.HasCurrent) return;

        if (LanSession.IsActive)
        {
            for (var i = 1; i < LanSession.PlayerCount; i++)
            {
                PlayerCharacter character = LanSession.GetSlotCharacter(i);
                float spawnOffsetX = CpuSpawnOffsetX * i;
                PlayerNode? remotePlayer = Room.Current.SpawnPlayer(
                    player.Position.X + spawnOffsetX,
                    player.SpawnPosition.Y,
                    character);
                remotePlayer?.IsCpu = false;
            }
        }
        else if (game.Session.PlayerCpu != PlayerCharacter.None && StageDirector.Current is not null)
        {
            PlayerNode? cpu = Room.Current.SpawnPlayer(player.Position.X + CpuSpawnOffsetX, player.SpawnPosition.Y,
                game.Session.PlayerCpu);
            cpu?.IsCpu = true;
        }
    }
}
