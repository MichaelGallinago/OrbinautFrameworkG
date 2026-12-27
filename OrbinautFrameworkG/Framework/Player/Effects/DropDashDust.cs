namespace Framework.Player.Effects;

public sealed partial class DropDashDust : OneShotDust
{
    protected override int LoopbackFrame => 9;
    protected override int FrameDuration => 2;
}
