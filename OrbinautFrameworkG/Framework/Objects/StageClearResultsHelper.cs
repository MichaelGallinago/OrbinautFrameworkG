using Framework.Core;
using Framework.Objects.Gui;
using Framework.Rooms;
using Framework.Rooms.StageDirectors;
using Godot;

namespace Framework.Objects;

public static class StageClearResultsHelper
{
    public static void ApplyEndBound(float positionX)
    {
        float viewWidth = Room.Current.GetView()?.Width ?? AspectRatio.ReferenceResolution.X;
        float endBound = MathF.Floor(positionX + viewWidth * 0.5f);
        Room.Current.EndBound = endBound;
        StageDirector.Current?.EndBound = endBound;
    }

    public static void DisposePreCreatedResults(ref GuiResults? precreatedResults)
    {
        if (precreatedResults is null ||
            !GodotObject.IsInstanceValid(precreatedResults) ||
            precreatedResults.IsInsideTree()) return;

        precreatedResults.QueueFree();
        precreatedResults = null;
    }

    public static void SpawnResults(Room room, PackedScene resultsPrefab, ref GuiResults? precreatedResults)
    {
        if (precreatedResults is not null)
        {
            room.SpawnInstance(precreatedResults, 0f, 0f);
            precreatedResults = null;
        }
        else
        {
            room.SpawnObject<GuiResults>(resultsPrefab, 0f, 0f);
        }
    }
}
