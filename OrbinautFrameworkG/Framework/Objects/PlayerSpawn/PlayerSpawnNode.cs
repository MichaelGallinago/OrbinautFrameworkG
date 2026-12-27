using Framework.GameObjects;
using Framework.Rooms;
using Framework.Utilities;
using Godot;

namespace Framework.Objects.PlayerSpawn;

[GameObject]
public sealed partial class PlayerSpawnNode : Node2D
{
    private const int FrameCount = 4;

    [Export] private int[] _excluded = [];

    [Export(PropertyHint.Range, "0,3,1")]
    private int Frame
    {
        get;
        set
        {
            field = value;
            this.QueueRedrawInEditor();
        }
    }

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
        Spawn();
    }

    public bool Spawn(Game? game = null, Room? room = null)
    {
        game ??= Game.Current;
        room ??= Room.Current;

        if (room.PlayerCount >= Room.PlayerMaxCount) return false;

        var main = (int)game.Session.PlayerMain;

        if (Frame == 0)
        {
            int count = _excluded.Length;
            for (var i = 0; i < count; i++)
                if (_excluded[i] == main)
                    return false;
        }
        else if (main % FrameCount != (Frame % FrameCount + FrameCount) % FrameCount)
        {
            return false;
        }

        room.SpawnPlayer(Position.X, Position.Y, game.Session.PlayerMain);
        return true;
    }
}
