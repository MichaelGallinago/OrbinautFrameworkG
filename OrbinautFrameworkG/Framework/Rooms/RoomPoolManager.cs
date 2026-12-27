using Framework.GameObjects;
using Framework.Objects;
using Framework.Objects.Gui;
using Framework.Player;
using Framework.Player.Enums;
using Godot;

namespace Framework.Rooms;

/// <summary>
///     Manages cached object pools and scene instance spawning for a room.
/// </summary>
public sealed class RoomPoolManager
{
    private readonly Dictionary<Type, ObjectPool> _pools = [];
    private readonly HashSet<PackedScene> _warmedPrefabs = [];

    public ObjectPool? GetPool<T>() where T : Node2D, IPoolable =>
        _pools.GetValueOrDefault(typeof(T));

    public void WarmUpPools(Room room)
    {
        if (room.Pools.Length == 0) return;

        Node parent = room.ResolveObjectsParent();
        foreach (PoolEntry entry in room.Pools)
        {
            if (!_warmedPrefabs.Add(entry.Prefab)) continue;

            var pool = new ObjectPool(entry.Prefab, parent, entry.InitialCapacity);
            _pools[pool.ItemType] = pool;
        }
    }

    public void Reset()
    {
        _pools.Clear();
        _warmedPrefabs.Clear();
    }

    public T SpawnObject<T>(Room room, PackedScene? prefab, float x, float y, int? zIndex = null)
        where T : Node2D, new()
    {
        if (_pools.TryGetValue(typeof(T), out ObjectPool? pool)) return (T)pool.Rent(x, y, zIndex);

        T instance = prefab?.Instantiate<T>() ?? new T();
        SpawnInstance(room, instance, x, y, zIndex);
        return instance;
    }

    public static void SpawnInstance(Room room, Node2D instance, float x, float y, int? zIndex = null)
    {
        if (instance is IGameObject gameObject)
            gameObject.Position = new Vector2(x, y);
        else
            instance.Position = new Vector2(x, y);

        if (zIndex.HasValue)
            instance.ZIndex = zIndex.Value;
        Node targetParent = instance is not (GuiResults or GuiGameOver or GuiPause or GuiHud or GuiTitleCard
            or GuiResultsSpecial or GuiSave)
            ? room.ResolveObjectsParent()
            : room;
        AddSpawnedChild(targetParent, instance);
    }

    public static PlayerNode? SpawnPlayer(Room room, float x, float y, PlayerCharacter playerType)
    {
        if (room.PlayerCount >= Room.PlayerMaxCount) return null;

        PackedScene? playerPrefab = Game.HasCurrent ? Game.Current.Catalog.PlayerPrefab : null;
        PlayerNode? player = playerPrefab?.Instantiate<PlayerNode>();
        if (player is null) return null;

        player.PlayerType = playerType;
        if (Game.HasCurrent)
            player.AnimationData = Game.Current.Catalog.GetAnimationData(playerType);
        player.Position = new Vector2(x, y);

        AddSpawnedChild(room.ResolveObjectsParent(), player);
        return player;
    }

    public static void AddSpawnedChild(Node targetParent, Node child)
    {
        if (!RoomSpawner.IsPopulating && !targetParent.IsNodeReady())
            targetParent.CallDeferred(Node.MethodName.AddChild, child);
        else
            targetParent.AddChild(child);
    }
}
