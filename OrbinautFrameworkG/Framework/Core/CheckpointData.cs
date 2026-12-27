namespace Framework.Core;

public readonly record struct CheckpointData(
    float X,
    float Y,
    int FrameCounter,
    float TopBound,
    float BottomBound,
    float LeftBound,
    float RightBound,
    int Index);
