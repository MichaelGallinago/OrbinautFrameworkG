using Framework.GameObjects;

namespace Framework.Camera;

public sealed partial class View
{
    private const float VelocityRecoveryPerStep = 0.25f;
    private const float TargetVerticalOffset = 16f;
    private const float MinBoundSpeed = 2f;

    private void UpdateData()
    {
        ViewData data = Data;
        float stepScale = Game.Current.StepScale;
        bool advanceBaseStep = Game.Current.AdvanceBaseStep;

        FollowTarget(data, stepScale);

        data.MaxVelocityX = RecoverVelocity(data.MaxVelocityX, CameraConstants.MaxVelocityX, stepScale);
        data.MaxVelocityY = RecoverVelocity(data.MaxVelocityY, CameraConstants.MaxVelocityY, stepScale);

        if (advanceBaseStep)
            UpdateShake(data);

        (data.RawX, data.PreviousPositionX, data.DelayX) = StepAxis(
            data.RawX, data.PreviousPositionX, data.VelocityX, data.DelayX, stepScale, advanceBaseStep);
        (data.RawY, data.PreviousPositionY, data.DelayY) = StepAxis(
            data.RawY, data.PreviousPositionY, data.VelocityY, data.DelayY, stepScale, advanceBaseStep);
    }

    private void FollowTarget(ViewData data, float stepScale)
    {
        IGameObject? target = data.Target;
        if (target is null) return;

        if (!target.IsAlive)
        {
            data.Target = null;
            return;
        }

        target.ActivateSelf();

        float deltaX = MathF.Floor(target.Position.X) - data.RawX - (Width >> 1);
        float deltaY = MathF.Floor(target.Position.Y) - data.RawY - (Height >> 1) + TargetVerticalOffset;

        data.VelocityX = GetFollowVelocityX(deltaX, data.MaxVelocityX, stepScale);
        data.VelocityY = GetFollowVelocityY(deltaY, data.MaxVelocityY, stepScale);
    }

    private static float GetFollowVelocityX(float delta, float maxVelocity, float stepScale) => delta switch
    {
        > 0f => MathF.Min(delta / stepScale, maxVelocity),
        < -CameraConstants.FreeSpaceX => MathF.Max((delta + CameraConstants.FreeSpaceX) / stepScale, -maxVelocity),
        _ => 0f
    };

    private static float GetFollowVelocityY(float delta, float maxVelocity, float stepScale) => delta switch
    {
        > CameraConstants.FreeSpaceY => MathF.Min((delta - CameraConstants.FreeSpaceY) / stepScale, maxVelocity),
        < -CameraConstants.FreeSpaceY => MathF.Max((delta + CameraConstants.FreeSpaceY) / stepScale, -maxVelocity),
        _ => 0f
    };

    private static float RecoverVelocity(float current, float max, float stepScale) =>
        current < max ? MathF.Min(current + VelocityRecoveryPerStep * stepScale, max) : current;

    private static void UpdateShake(ViewData data)
    {
        if (data.ShakeTimer <= 0)
        {
            data.ShakeOffset = 0;
            return;
        }

        data.ShakeOffset = data.ShakeOffset switch
        {
            0 => data.ShakeTimer,
            < 0 => -1 - data.ShakeOffset,
            _ => -data.ShakeOffset
        };

        data.ShakeTimer--;
    }

    private static (float Raw, float Previous, int Delay) StepAxis(
        float raw, float previous, float velocity, int delay, float stepScale, bool advanceBaseStep) => delay switch
    {
        0 => (raw + velocity * stepScale, raw, 0),
        > 0 when advanceBaseStep => (raw, previous, delay - 1),
        _ => (raw, previous, delay)
    };

    private void UpdateBoundTargets()
    {
        ViewData data = Data;
        if (data.CameraBoundSpeed <= 0) return;

        float speed = MathF.Max(MinBoundSpeed, data.CameraBoundSpeed) * Game.Current.StepScale;

        data.TopBound = StepTopBound(data.TopBound, data.TopBoundTarget, FinalY, speed);
        data.BottomBound = StepBottomBound(
            data.BottomBound, data.BottomBoundTarget, FinalY + Height, speed);
    }

    private static float StepTopBound(float current, float target, float cameraTop, float speed)
    {
        if (current < target)
            return cameraTop >= target
                ? target
                : MathF.Min(MathF.Max(current, cameraTop) + speed, target);

        return current > target ? MathF.Max(target, current - speed) : current;
    }

    private static float StepBottomBound(float current, float target, float cameraBottom, float speed)
    {
        if (current < target) return MathF.Min(current + speed, target);

        if (current > target)
            return cameraBottom <= target
                ? target
                : MathF.Max(target, MathF.Min(cameraBottom, current) - speed);

        return current;
    }
}
