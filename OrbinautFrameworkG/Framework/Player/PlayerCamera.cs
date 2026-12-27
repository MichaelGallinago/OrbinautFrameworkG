using Framework.Camera;
using Framework.Player.Enums;
using Framework.Rooms;
using Framework.Utilities;

namespace Framework.Player;

public static class PlayerCamera
{
    private const float CenterOffsetY = 16f;
    private const float ShiftDistance = 64f;
    private const float ShiftSpeed = 2f;
    private const float ShiftMinSpeed = 6f;
    private const float GroundedLimitFastSpeed = 8f;
    private const float VerticalShiftSpeed = 2f;
    private const int GroundedLimitSlow = 6;
    private const int GroundedLimitFast = 16;
    private const int DuckOffset = 88;
    private const int LookUpOffset = -104;

    public static void Update(PlayerNode player)
    {
        Game game = Game.Current;
        ViewData? viewData = player.ViewDataReference;
        if (viewData is null) return;

        if (viewData.Target is not null || player.PlayerIndex != viewData.Index) return;

        float borderX = game.Rules.CdCamera ? 0f : CameraConstants.FreeSpaceX;
        const float borderY = CameraConstants.FreeSpaceY;

        View? view = Room.Current.GetView(viewData.Index);
        if (view is null) return;

        int halfWidth = view.Width >> 1;
        int halfHeight = view.Height >> 1;
        float stepScale = player.StepScale;
        float targetX = MathF.Floor(player.Position.X) - viewData.RawX - halfWidth;
        float targetY = MathF.Floor(player.Position.Y) - viewData.RawY - halfHeight + CenterOffsetY;

        UpdateHorizontalVelocity(viewData, targetX, borderX, stepScale);
        UpdateVerticalVelocity(player, viewData, targetY, borderY, stepScale);

        if (game.Rules.CdCamera)
            UpdateCdHorizontalOffset(player, viewData, stepScale);

        UpdateVerticalLookOffset(player, game, viewData, stepScale);
    }

    public static void SetDelay(PlayerNode player, int delay)
    {
        Game game = Game.Current;
        ViewData? viewData = player.ViewDataReference;
        if (viewData is null) return;
        if (game.Rules.CdCamera || viewData.Target is not null || viewData.Index != player.PlayerIndex) return;

        viewData.DelayX = delay;
    }

    private static void UpdateHorizontalVelocity(ViewData viewData, float targetX, float borderX, float stepScale)
    {
        float maxVelocityX = viewData.MaxVelocityX;

        if (targetX > 0f)
            viewData.VelocityX = MathF.Min(targetX / stepScale, maxVelocityX);
        else if (targetX < -borderX)
            viewData.VelocityX = MathF.Max((targetX + borderX) / stepScale, -maxVelocityX);
        else
            viewData.VelocityX = 0f;
    }

    private static void UpdateVerticalVelocity(
        PlayerNode player,
        ViewData viewData,
        float targetY,
        float borderY,
        float stepScale)
    {
        if (player.IsGrounded)
        {
            if (player.Animation == PlayerAnimation.Spin) targetY -= player.RadiusYNormal - player.RadiusY;

            int limit = Math.Abs(player.Speed) < GroundedLimitFastSpeed
                ? GroundedLimitSlow
                : GroundedLimitFast;

            viewData.VelocityY = Math.Clamp(targetY / stepScale, -limit, limit);
        }
        else if (targetY > borderY)
        {
            viewData.VelocityY = MathF.Min((targetY - borderY) / stepScale, viewData.MaxVelocityY);
        }
        else if (targetY < -borderY)
        {
            viewData.VelocityY = MathF.Max((targetY + borderY) / stepScale, -viewData.MaxVelocityY);
        }
        else
        {
            viewData.VelocityY = 0f;
        }
    }

    private static void UpdateCdHorizontalOffset(PlayerNode player, ViewData viewData, float stepScale)
    {
        float shiftDirection = player.Speed != 0f ? MathF.Sign(player.Speed) : player.Facing;

        if (Math.Abs(player.Speed) >= ShiftMinSpeed || player.Action == PlayerAction.SpinDash)
        {
            if (viewData.DelayX == 0 && !viewData.OffsetX.IsExactlyEqual(ShiftDistance * shiftDirection))
                viewData.OffsetX = MathG.MoveToward(
                    viewData.OffsetX,
                    ShiftDistance * shiftDirection,
                    ShiftSpeed * stepScale);
        }
        else if (viewData.OffsetX != 0f)
        {
            viewData.OffsetX = MathG.MoveToward(viewData.OffsetX, 0f, ShiftSpeed * stepScale);
        }
    }

    private static void UpdateVerticalLookOffset(PlayerNode player, Game game, ViewData viewData, float stepScale)
    {
        bool doShiftDown = player.Animation == PlayerAnimation.Duck;
        bool doShiftUp = player.Animation == PlayerAnimation.LookUp;

        if (doShiftDown || doShiftUp)
        {
            if (game.AdvanceBaseStep && player is { CameraViewTimer: > 0, State: PlayerState.Default })
                player.CameraViewTimer--;
        }
        else if (game.Rules.SpinDash || game.Rules.Dash)
        {
            player.CameraViewTimer = PlayerNode.CameraViewTimerDefault;
        }

        if (player.CameraViewTimer > 0)
        {
            if (viewData.OffsetY != 0f)
                viewData.OffsetY = MathG.MoveToward(viewData.OffsetY, 0f, VerticalShiftSpeed * stepScale);
        }
        else if (doShiftDown && viewData.OffsetY < DuckOffset)
        {
            viewData.OffsetY = MathF.Min(viewData.OffsetY + VerticalShiftSpeed * stepScale, DuckOffset);
        }
        else if (doShiftUp && viewData.OffsetY > LookUpOffset)
        {
            viewData.OffsetY = MathF.Max(viewData.OffsetY - VerticalShiftSpeed * stepScale, LookUpOffset);
        }
    }
}
