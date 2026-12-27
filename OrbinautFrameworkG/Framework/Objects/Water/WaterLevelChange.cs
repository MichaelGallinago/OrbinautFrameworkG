using Framework.Camera;
using Framework.Culling;
using Framework.GameObjects;
using Framework.Player.Enums;
using Framework.Rooms;
using Godot;

namespace Framework.Objects.Water;

[GameObject]
[Culler(CullAction.Pause)]
public sealed partial class WaterLevelChange : Node2D
{
    [Export] private float _targetLevel;
    [Export] private int _velocity;

    public void OnRoomStart() => EarlyUpdatePost();

    public void EarlyUpdatePost()
    {
        Room room = Room.Current;
        bool debugMode = room.GetPlayer(0) is { State: PlayerState.DebugMode };
        Visible = debugMode;

        WaterNode? water = room.Water;
        if (water is null) return;

        Rect2 boundingBox = GetBoundingBox();
        float left = MathF.Floor(boundingBox.Position.X);
        float top = MathF.Floor(boundingBox.Position.Y);
        float right = MathF.Floor(boundingBox.End.X) - 1f;
        float bottom = MathF.Floor(boundingBox.End.Y) - 1f;

        for (var i = 0; i < CullingConstants.ViewCount; i++)
        {
            View? view = room.GetView(i);
            if (view is null || !view.Visible) continue;

            float x = view.Data.RawX + view.Width * 0.5f;
            float y = view.Data.RawY + view.Height * 0.5f;

            if (x < left || x > right || y < top || y > bottom) continue;

            ApplyLevel(water);
        }
    }

    private void ApplyLevel(WaterNode water)
    {
        if (_velocity == 0)
        {
            water.CurrentLevel = _targetLevel;
            water.TargetLevel = _targetLevel;
        }
        else
        {
            water.TargetLevel = _targetLevel;
            water.Velocity = Math.Abs(_velocity);
        }
    }
}
