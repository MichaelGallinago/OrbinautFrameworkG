using Framework.GameObjects;

namespace Framework.Camera;

public sealed class ViewData
{
    public int Index { get; set; }
    public bool AllowUpdates { get; set; }
    public IGameObject? Target { get; set; }
    public float MaxVelocityX { get; set; }
    public float MaxVelocityY { get; set; }
    public float VelocityX { get; set; }
    public float VelocityY { get; set; }
    public float RawX { get; set; }
    public float RawY { get; set; }
    public float PreviousPositionX { get; set; }
    public float PreviousPositionY { get; set; }
    public int DelayX { get; set; }
    public int DelayY { get; set; }
    public float OffsetX { get; set; }
    public float OffsetY { get; set; }
    public float TopBound { get; set; }
    public float LeftBound { get; set; }
    public float RightBound { get; set; }
    public float BottomBound { get; set; }
    public float TopBoundTarget { get; set; }
    public float BottomBoundTarget { get; set; }
    public int CameraBoundSpeed { get; set; }
    public int ShakeTimer { get; set; }
    public int ShakeOffset { get; set; }
    public int CoarseX { get; set; }
    public int CoarseY { get; set; }
}
