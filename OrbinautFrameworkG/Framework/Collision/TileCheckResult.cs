namespace Framework.Collision;

public readonly struct TileCheckResult(float distance, float angle, int point = 0)
{
    public readonly float Distance = distance;
    public readonly float Angle = angle;
    public readonly int Point = point;
}
