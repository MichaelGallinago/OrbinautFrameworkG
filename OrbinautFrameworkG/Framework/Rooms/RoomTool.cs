using Framework.GameObjects;
using Framework.Utilities;
using Godot;

namespace Framework.Rooms;

[Tool]
[EditorRedraw(EditorRedrawTriggers.Visibility)]
public sealed partial class Room
{
    private static readonly Color EditorBoundsColor = new(0.5f, 0.5f, 0.5f, 0.5f);

    public override void _Draw()
    {
        if (!EngineState.IsEditor || !Visible) return;
        if (RoomWidth <= 0 || RoomHeight <= 0) return;

        var corner = new Vector2(RoomWidth, RoomHeight);
        DrawLine(new Vector2(RoomWidth, 0f), corner, EditorBoundsColor);
        DrawLine(new Vector2(0f, RoomHeight), corner, EditorBoundsColor);
    }
}
