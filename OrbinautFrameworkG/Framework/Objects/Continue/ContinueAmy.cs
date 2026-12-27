namespace Framework.Objects.Continue;

public sealed partial class ContinueAmy : ParentContinue
{
    private const float ChargeTarget = 8f;
    private const float ChargeAcceleration = 0.125f;
    private const int InitialDuration = 6;
    private const int PositionOffsetY = 2;

    public override void _Ready() =>
        InitializeContinue(ChargeTarget, ChargeAcceleration, InitialDuration, PositionOffsetY, true);
}
