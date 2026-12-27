namespace Framework.Objects.Continue;

public sealed partial class ContinueKnuckles : ParentContinue
{
    private const float ChargeTarget = 8f;
    private const float ChargeAcceleration = 0.125f;
    private const int InitialDuration = 12;

    public override void _Ready() => InitializeContinue(ChargeTarget, ChargeAcceleration, InitialDuration);
}
