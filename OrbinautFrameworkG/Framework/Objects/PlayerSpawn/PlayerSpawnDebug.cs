using Framework.Camera;
using Framework.Culling;
using Framework.GameObjects;
using Framework.Player;
using Framework.Rooms;
using Framework.Rooms.StageDirectors;
using Godot;

namespace Framework.Objects.PlayerSpawn;

[GameObject]
public sealed partial class PlayerSpawnDebug : Node2D
{
    private const float CameraCenterOffsetY = 16f;

    public override void _Ready()
    {
#if TOOLS
        if (Engine.IsEditorHint())
        {
            QueueRedraw();
            return;
        }
#endif
        if (RoomSpawner.IsLoadingRoom) return;

        QueueFree();
        Apply();
    }

    public void Apply(Game? game = null, Room? room = null)
    {
        game ??= Game.Current;
        room ??= Room.Current;

        if (!game.DevMode) return;

        if (room.RoomHeight > 0)
            for (var i = 0; i < CullingConstants.ViewCount; i++)
            {
                if (StageDirector.Current is not null)
                    StageDirector.Current.BottomBound[i] = room.RoomHeight;

                View? view = room.GetView(i);
                if (view is null) continue;

                ViewData viewData = view.Data;
                viewData.BottomBound = room.RoomHeight;
                viewData.BottomBoundTarget = room.RoomHeight;
                view.Data = viewData;
            }

        for (var i = 0; i < room.PlayerCount; i++)
        {
            PlayerNode? player = room.GetPlayer(i);
            if (player is null) continue;

            player.Position = new Vector2(Position.X, Position.Y - player.RadiusY);
            player.Replay.FillRecords(player);

            ViewData? data = player.ViewDataReference;
            if (data is null || data.Index != player.PlayerIndex) continue;

            View? view = room.GetView(player.PlayerIndex);
            if (view is null) continue;

            data.RawX = MathF.Floor(player.Position.X) - (view.Width >> 1);
            data.RawY = MathF.Floor(player.Position.Y) - (view.Height >> 1) + CameraCenterOffsetY;
            view.Data = data;
            view.SetCameraPosition();
        }
    }
}
