namespace Framework.Objects.Continue;

public sealed partial class ContinueTails : ParentContinue
{
    private const float ChargeTarget = 8f;
    private const float ChargeAcceleration = 0.125f;
    private const int InitialDuration = 24;
    private const int PositionOffsetY = 3;

    public override void _Ready() =>
        InitializeContinue(ChargeTarget, ChargeAcceleration, InitialDuration, PositionOffsetY, true);
}
