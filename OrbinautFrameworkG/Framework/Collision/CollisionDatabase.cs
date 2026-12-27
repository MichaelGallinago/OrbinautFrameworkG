using Godot;

namespace Framework.Collision;

/// <summary>
///     Database associating tile sets with their collision geometry data.
/// </summary>
[GlobalClass]
public sealed partial class CollisionDatabase : Resource
{
    private readonly Dictionary<TileSet, TileDataResource> _registry = new();
    private bool _initialized;

    /// <summary>
    ///     Predefined entries configured in the resource.
    /// </summary>
    [Export]
    public CollisionEntry[] Entries { get; set; } = [];

    /// <summary>
    ///     Registers a tile data resource for the specified tile set.
    /// </summary>
    public void Register(TileSet tileSet, TileDataResource data)
    {
        EnsureInitialized();
        _registry[tileSet] = data;
    }

    /// <summary>
    ///     Retrieves the collision data registered for the specified tile set, or null if not found.
    /// </summary>
    public TileDataResource? Get(TileSet tileSet)
    {
        EnsureInitialized();
        return _registry.GetValueOrDefault(tileSet);
    }

    /// <summary>
    ///     Clears all registered collision data.
    /// </summary>
    public void Clear()
    {
        _initialized = true;
        _registry.Clear();
    }

    /// <summary>
    ///     Registers all predefined entries into the internal registry.
    /// </summary>
    public void RegisterAll()
    {
        _registry.Clear();
        _initialized = false;
        EnsureInitialized();
    }

    private void EnsureInitialized()
    {
        if (_initialized) return;
        _initialized = true;

        foreach (CollisionEntry entry in Entries)
            _registry[entry.TileSet] = entry.Data;
    }
}
