using Framework.Utilities;

namespace Framework.Core;

/// <summary>
///     Tracks simulation tick rates, step scaling, frame counters, and oscillation timing.
/// </summary>
public sealed class SimulationClock
{
    private float _oscillationPhase;

    public int GameSpeed { get; private set; } = Game.GameSpeedDefault;
    public int PhysicsTickRate { get; private set; } = Game.PhysicsTickRateDefault;
    public float StepScale { get; private set; } = 1f;
    public bool AdvanceBaseStep { get; private set; } = true;

    /// <summary>
    ///     Fractional progress in <c>[0, 1)</c> since the last 60 Hz base step; always zero at 60 Hz.
    /// </summary>
    public float BaseStepFraction { get; private set; }

    public int FrameCounter { get; private set; }

    public float OscillationAngle { get; private set; }

    public int SetGameSpeed(int speed)
    {
        GameSpeed = Math.Max(1, speed);
        return ComputeEffectiveTickRate();
    }

    public int SetPhysicsTickRate(int rate)
    {
        PhysicsTickRate = Math.Max(1, rate);
        return ComputeEffectiveTickRate();
    }

    public void SetFrameCounter(int value, bool inPhysicsStep)
    {
        FrameCounter = value;
        if (inPhysicsStep) return;

        _oscillationPhase = value;
        OscillationAngle = _oscillationPhase * MathG.AngleIncrement;
    }

    public void BeginStep()
    {
        BaseStepFraction += StepScale;
        AdvanceBaseStep = BaseStepFraction >= 1f;
        if (AdvanceBaseStep)
            BaseStepFraction -= 1f;
    }

    public bool AdvanceSimulation()
    {
        _oscillationPhase += StepScale;
        OscillationAngle = _oscillationPhase * MathG.AngleIncrement;

        if (!AdvanceBaseStep) return false;

        FrameCounter++;
        return true;
    }

    public void ResetAll()
    {
        FrameCounter = 0;
        _oscillationPhase = 0f;
        OscillationAngle = 0f;
    }

    public void ResetPerRoom(bool resetFrameCounter)
    {
        BaseStepFraction = 0f;
        AdvanceBaseStep = true;
        if (resetFrameCounter)
            FrameCounter = 0;

        _oscillationPhase = FrameCounter;
        OscillationAngle = _oscillationPhase * MathG.AngleIncrement;
    }

    private int ComputeEffectiveTickRate()
    {
        StepScale = MathG.Clamp01(Game.GameSpeedDefault / (float)PhysicsTickRate);
        return GameSpeed == Game.GameSpeedDefault
            ? PhysicsTickRate
            : Math.Max(1, (int)MathF.Round(PhysicsTickRate * (GameSpeed / (float)Game.GameSpeedDefault)));
    }
}
