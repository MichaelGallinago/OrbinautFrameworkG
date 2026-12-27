using Framework.Core;
using Framework.GameObjects;
using Godot;

namespace Framework.Save;

/// <summary>
///     Tracks collected giant rings, pending entry coordinates, and checkpoint recovery state across rooms.
/// </summary>
public sealed class GiantRingSession
{
    private readonly List<IGameObject> _instances = [];

    public Vector2? EntryPosition { get; set; }
    public CheckpointData? SavedState { get; set; }
    public HashSet<Vector2> Collected { get; } = [];

    /// <summary>
    ///     Registers a collected giant ring instance and records its position.
    /// </summary>
    public void Add(IGameObject item)
    {
        _instances.Add(item);
        Collected.Add(item.Position);
    }

    /// <summary>
    ///     Determines whether the given giant ring instance is currently registered.
    /// </summary>
    public bool Contains(IGameObject item) => _instances.Contains(item);

    /// <summary>
    ///     Determines whether the giant ring instance or its position has already been collected.
    /// </summary>
    public bool IsCollected(IGameObject item) =>
        _instances.Contains(item) || Collected.Contains(item.Position);

    /// <summary>
    ///     Clears all giant ring tracking state for a new stage or session reset.
    /// </summary>
    public void Clear()
    {
        _instances.Clear();
        Collected.Clear();
        EntryPosition = null;
        SavedState = null;
    }

    public void ClearInstances() => _instances.Clear();
}
