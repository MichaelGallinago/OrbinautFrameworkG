namespace Framework.Objects.Continue;

public sealed partial class ContinueTailsBuddy : ParentContinue
{
    private const float ChargeTarget = 7.125f;
    private const float ChargeAcceleration = 0.09375f;
    private const int InitialDuration = 10;

    public override void _Ready() =>
        InitializeContinue(ChargeTarget, ChargeAcceleration, InitialDuration, useDashFrames: true);
}
