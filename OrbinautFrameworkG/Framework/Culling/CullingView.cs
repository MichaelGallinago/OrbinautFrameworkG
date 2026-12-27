namespace Framework.Culling;

public readonly struct CullingView(int left, int top, int right, int bottom, int cameraY, int bottomBound)
{
    public readonly int Left = left;
    public readonly int Top = top;
    public readonly int Right = right;
    public readonly int Bottom = bottom;
    public readonly int CameraY = cameraY;
    public readonly int BottomBound = bottomBound;
}
