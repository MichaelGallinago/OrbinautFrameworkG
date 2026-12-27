using Framework.Camera;
using Framework.Core;
using Framework.GameObjects;
using Framework.Input;
using Framework.Player.Enums;
using Framework.Rooms;
using Godot;

namespace Framework.Player.Cpu;

public static class PlayerCpu
{
    private const int JumpFrequency = 64;
    private const int AutoJumpSlowPeriod = JumpFrequency * 4;
    private const int CpuControlDuration = 600;
    private const int StuckCheckInterval = 128;
    private const int StuckJumpInterval = 32;
    private const int RespawnTimerThreshold = 300;
    private const float RespawnSpawnOffsetY = 32f;
    private const float WaterSurfaceMargin = 16f;
    private const float RespawnCatchupStepDivisor = 16f;
    private const float RespawnMaxCatchupSpeed = 12f;
    private const float S3LeaderSlowSpeedThreshold = 4f;
    private const float S3IdleOffsetX = 32f;
    private const float S3MaxFollowDistanceX = 48f;
    private const float S2MaxFollowDistanceX = 16f;
    private const float AutoJumpDistanceX = 64f;
    private const float AutoJumpThresholdY = -32f;

    private const uint LeftBit = 1u << (int)InputAction.Left;
    private const uint RightBit = 1u << (int)InputAction.Right;
    private const uint DownBit = 1u << (int)InputAction.Down;
    private const uint Action1Bit = 1u << (int)InputAction.Action1;
    private const uint Action2Bit = 1u << (int)InputAction.Action2;
    private const uint Action3Bit = 1u << (int)InputAction.Action3;
    private const uint Actions = Action1Bit | Action2Bit | Action3Bit;

    public static void Update(PlayerNode player, Game? game = null)
    {
        if (player.PlayerIndex == 0) return;

        game ??= Game.Current;

        CpuBehaviour cpuBehaviour = game.Rules.CpuBehaviour;
        int delay = PlayerNode.ParameterCpuDelay * player.PlayerIndex;
        bool canReceiveInput = player.PlayerIndex < InputSystem.SlotCount;

        if (canReceiveInput)
            if (player.InputPressActionAny() ||
                (player.InputPress.Press & (LeftBit | RightBit | (1u << (int)InputAction.Up) | DownBit)) != 0)
                player.CpuControlTimer = CpuControlDuration;

        PlayerNode? cpuTarget = Room.Current.GetPlayer(0);
        if (cpuTarget is null) return;
        player.CpuTarget = cpuTarget;

        if (IsCarried(player))
        {
            SyncZOrder(player, cpuTarget);
            if (!HandleLeaderDeath(player, cpuTarget))
                UpdateCarriedInput(player, game);

            return;
        }

        switch (player.CpuState)
        {
            case CpuState.RespawnInit: UpdateRespawnInit(player, cpuTarget, game, canReceiveInput); break;
            case CpuState.Respawn: UpdateRespawn(player, cpuTarget, game, cpuBehaviour, delay); break;
            case CpuState.Main: UpdateMain(player, cpuTarget, game, cpuBehaviour, delay); break;
            case CpuState.Stuck: UpdateStuck(player, cpuTarget, game); break;
        }
    }

    private static void UpdateRespawnInit(PlayerNode player, PlayerNode cpuTarget, Game game, bool canReceiveInput)
    {
        if (canReceiveInput && !player.InputDownActionAny() && !player.InputDown.IsDown(InputAction.Start))
            if (game.FrameCounter % JumpFrequency != 0 || !cpuTarget.IsInteractable)
                return;

        int targetHeight = Room.Current.GetView(cpuTarget.ViewDataReference?.Index ?? 0)?.Height ??
                           AspectRatio.ReferenceResolution.Y;
        player.Position = new Vector2(cpuTarget.Position.X, cpuTarget.Position.Y - targetHeight + RespawnSpawnOffsetY);
        player.Visible = true;
        player.CpuState = CpuState.Respawn;

        ViewData? viewData = player.ViewDataReference;
        if (viewData is not null && viewData.Index == player.PlayerIndex)
            viewData.AllowUpdates = true;
    }

    private static void UpdateRespawn(PlayerNode player, PlayerNode cpuTarget, Game game, CpuBehaviour cpuBehaviour,
        int delay)
    {
        if (StartRespawn(player)) return;

        UpdateRespawnAnimation(player);

        if (delay >= cpuTarget.RecordedData.Count) return;

        PlayerNode.PlayerRecord followData = cpuTarget.RecordedData[delay];
        float targetX = followData.X;
        float targetY = followData.Y;

        float? waterLevel = Room.Current.WaterLevel;
        if (cpuBehaviour == CpuBehaviour.S2 && waterLevel is not null)
            targetY = MathF.Min(waterLevel.Value - WaterSurfaceMargin, targetY);

        bool reachedTarget = MoveTowardRespawnTarget(player, cpuTarget, game, targetX, targetY);

        if (cpuBehaviour == CpuBehaviour.S3 && (game.State != GameState.Normal || cpuTarget.State == PlayerState.Death))
            return;

        if (!reachedTarget) return;

        player.CpuState = CpuState.Main;
        player.Animation = PlayerAnimation.Move;
        player.State = PlayerState.Default;
        player.SecondaryLayer = cpuTarget.SecondaryLayer;
    }

    private static void UpdateRespawnAnimation(PlayerNode player)
    {
        switch (player.PlayerType)
        {
            case PlayerCharacter.Sonic:
            case PlayerCharacter.Amy: player.Animation = PlayerAnimation.Spin; break;
            case PlayerCharacter.Knuckles: player.Animation = PlayerAnimation.GlideAir; break;

            case PlayerCharacter.Tails:
                player.Animation = player.IsUnderwater ? PlayerAnimation.Swim : PlayerAnimation.Fly;
                player.PlayTailsSound();
                break;
        }
    }

    private static bool MoveTowardRespawnTarget(
        PlayerNode player,
        PlayerNode cpuTarget,
        Game game,
        float targetX,
        float targetY)
    {
        float distanceX = MathF.Floor(player.Position.X) - targetX;
        float distanceY = MathF.Floor(player.Position.Y) - targetY;

        float positionX = player.Position.X;
        float positionY = player.Position.Y;

        if (distanceX != 0f)
        {
            float absDistanceX = MathF.Abs(distanceX);
            float velocityX = (MathF.Abs(cpuTarget.VelocityX) +
                               MathF.Min(MathF.Floor(absDistanceX / RespawnCatchupStepDivisor),
                                   RespawnMaxCatchupSpeed) + 1f) * game.StepScale;
            int direction = distanceX > 0f ? -1 : 1;
            player.Facing = direction;

            if (velocityX >= absDistanceX)
            {
                velocityX = absDistanceX;
                distanceX = 0f;
            }

            positionX += direction * velocityX;
        }

        if (distanceY != 0f)
            positionY -= MathF.Sign(distanceY) * MathF.Min(MathF.Abs(distanceY), game.StepScale);

        player.Position = new Vector2(positionX, positionY);

        return distanceX == 0f && distanceY == 0f;
    }

    private static void SyncZOrder(PlayerNode player, PlayerNode cpuTarget)
    {
        if (player.ZAsRelative != cpuTarget.ZAsRelative)
            player.ZAsRelative = cpuTarget.ZAsRelative;

        int targetZIndex = cpuTarget.ZIndex - player.PlayerIndex;
        if (player.ZIndex != targetZIndex)
            player.ZIndex = targetZIndex;
    }

    private static bool HandleLeaderDeath(PlayerNode player, PlayerNode cpuTarget)
    {
        if (cpuTarget.State != PlayerState.Death) return false;

        player.State = PlayerState.ManualNoInteract;
        player.CpuState = CpuState.Respawn;
        player.ResetSubstate();
        return true;
    }

    private static void UpdateCarriedInput(PlayerNode player, Game game)
    {
        if (player.CpuControlTimer > 0)
        {
            if (game.AdvanceBaseStep)
                player.CpuControlTimer--;
        }
        else
        {
            player.InputPress = default;
            player.InputDown = default;
            player.CpuAutoJump = false;
        }
    }

    private static void UpdateMain(PlayerNode player, PlayerNode cpuTarget, Game game, CpuBehaviour cpuBehaviour,
        int delay)
    {
        SyncZOrder(player, cpuTarget);

        if (HandleLeaderDeath(player, cpuTarget)) return;
        if (StartRespawn(player)) return;
        if (!player.IsAutonomous) return;
        if (player.CarryTarget is not null) return;

        if (player.CpuControlTimer > 0)
        {
            if (game.AdvanceBaseStep)
                player.CpuControlTimer--;
            if (!player.InputLockControl) return;
        }

        if (delay >= cpuTarget.RecordedData.Count) return;

        PlayerNode.PlayerRecord followData = cpuTarget.RecordedData[delay];
        uint press = game.AdvanceBaseStep ? followData.Press.Press : 0u;
        uint down = followData.Down.Down;
        float targetX = followData.X;
        float targetY = followData.Y;
        IGameObject? targetPushFlag = followData.SetPushAnimationBy;
        int targetFacing = followData.Facing;

        if (player.GroundLockTimer != 0 && player.Speed == 0f)
            player.CpuState = CpuState.Stuck;

        if (cpuBehaviour == CpuBehaviour.S3 && MathF.Abs(cpuTarget.Speed) < S3LeaderSlowSpeedThreshold &&
            cpuTarget.OnObject is null)
            targetX -= S3IdleOffsetX;

        var doAutoJump = true;

        if (player.SetPushAnimationBy is null || targetPushFlag is not null)
        {
            float distanceX = ApplyFollowSteering(
                player, game, cpuBehaviour, targetX, targetFacing, ref down, ref press);
            doAutoJump = UpdateAutoJumpState(player, game, distanceX, targetY, ref down);
        }

        ApplyAutoJumpPress(player, cpuTarget, game, doAutoJump, ref down, ref press);

        player.InputPress = new InputFrame(player.InputPress.Down, press);
        player.InputDown = new InputFrame(down, player.InputDown.Press);
    }

    private static float ApplyFollowSteering(
        PlayerNode player,
        Game game,
        CpuBehaviour cpuBehaviour,
        float targetX,
        int targetFacing,
        ref uint down,
        ref uint press)
    {
        float distanceX = targetX - MathF.Floor(player.Position.X);

        if (distanceX != 0f)
        {
            float maxDistanceX = cpuBehaviour == CpuBehaviour.S3 ? S3MaxFollowDistanceX : S2MaxFollowDistanceX;

            if (distanceX > 0f)
            {
                if (distanceX > maxDistanceX)
                {
                    down &= ~LeftBit;
                    press &= ~LeftBit;
                    down |= RightBit;
                    press |= RightBit;
                }
            }
            else if (distanceX < -maxDistanceX)
            {
                down |= LeftBit;
                press |= LeftBit;
                down &= ~RightBit;
                press &= ~RightBit;
            }

            int distanceSign = MathF.Sign(distanceX);

            if (player.Speed != 0f && MathF.Sign(player.Facing) == distanceSign)
                player.Position = new Vector2(player.Position.X + distanceSign * game.StepScale, player.Position.Y);
        }
        else
        {
            player.Facing = targetFacing;
        }

        return distanceX;
    }

    private static bool UpdateAutoJumpState(
        PlayerNode player,
        Game game,
        float distanceX,
        float targetY,
        ref uint down)
    {
        if (!player.CpuAutoJump)
            return (distanceX < AutoJumpDistanceX || game.FrameCounter % AutoJumpSlowPeriod == 0) &&
                   targetY - MathF.Floor(player.Position.Y) <= AutoJumpThresholdY;

        down |= Actions;

        if (!player.IsGrounded) return false;
        player.CpuAutoJump = false;
        return true;
    }

    private static void ApplyAutoJumpPress(
        PlayerNode player,
        PlayerNode cpuTarget,
        Game game,
        bool doAutoJump,
        ref uint down,
        ref uint press)
    {
        doAutoJump &= player.Animation != PlayerAnimation.Duck;
        doAutoJump &= cpuTarget.Animation != PlayerAnimation.Wait;
        doAutoJump &= game.AdvanceBaseStep && game.FrameCounter % JumpFrequency == 0;

        if (!doAutoJump) return;

        press |= Actions;
        down |= Actions;
        player.CpuAutoJump = true;
    }

    private static void UpdateStuck(PlayerNode player, PlayerNode cpuTarget, Game game)
    {
        if (StartRespawn(player)) return;
        if (player.GroundLockTimer != 0 || player.CpuControlTimer != 0 || player.Speed != 0f) return;

        if (player.Animation == PlayerAnimation.Idle)
            player.Facing = MathF.Floor(cpuTarget.Position.X) >= MathF.Floor(player.Position.X) ? 1 : -1;

        uint down = player.InputDown.Down | DownBit;
        uint press = player.InputPress.Press;

        switch (game.AdvanceBaseStep)
        {
            case true when game.FrameCounter % StuckCheckInterval == 0:
                down &= ~DownBit;
                press &= ~Actions;
                player.CpuState = CpuState.Main;
                break;
            case true when game.FrameCounter % StuckJumpInterval == 0:
                press |= Actions;
                break;
        }

        player.InputDown = new InputFrame(down, player.InputDown.Press);
        player.InputPress = new InputFrame(player.InputPress.Down, press);
    }

    private static bool IsCarried(PlayerNode player)
    {
        if (player.State != PlayerState.Manual || !Room.HasCurrent) return false;

        ReadOnlySpan<PlayerNode> players = Room.Current.Players;
        for (var i = 0; i < players.Length; i++)
            if (ReferenceEquals(players[i].CarryTarget, player))
                return true;

        return false;
    }

    private static bool StartRespawn(PlayerNode player)
    {
        float rightBound = player.ViewDataReference?.RightBound ?? float.MaxValue;
        if (player.IsDrawn() || player.Position.X >= rightBound)
        {
            player.CpuTimerRespawn = 0;
            return false;
        }

        if ((!Game.Current.AdvanceBaseStep || ++player.CpuTimerRespawn < RespawnTimerThreshold) &&
            player.OnObject is not { IsAlive: false }) return false;

        player.Respawn();
        return true;
    }
}
