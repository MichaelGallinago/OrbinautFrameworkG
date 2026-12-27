using Framework.GameObjects;
using Godot;

namespace Framework.Culling;

[GameObject]
public sealed partial class CullerSubject : Node2D
{
    public int StepCount { get; private set; }
    public int RecreateCount { get; private set; }
    public int CulledAtTick { get; private set; }

    [Export] public CullAction Action { get; set; }
    public void EarlyUpdatePost() => StepCount++;
    public void ReCreate() => RecreateCount++;
    public void OnCulled() => CulledAtTick = Game.Current.FrameCounter;

    public override void _Ready() => CreateCuller(Action);
}
