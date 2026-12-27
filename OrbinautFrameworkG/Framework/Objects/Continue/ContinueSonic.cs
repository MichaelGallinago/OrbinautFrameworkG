namespace Framework.Objects.Continue;

public sealed partial class ContinueSonic : ParentContinue
{
    private const float ChargeTarget = 8f;
    private const float ChargeAcceleration = 0.125f;
    private const int InitialDuration = 10;

    public override void _Ready() => InitializeContinue(ChargeTarget, ChargeAcceleration, InitialDuration);
}
