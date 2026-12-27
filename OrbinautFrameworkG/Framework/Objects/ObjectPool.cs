using Framework.GameObjects;
using Framework.Rooms;
using Godot;

namespace Framework.Objects;

/// <summary>
///     Pre-warmed pool of reusable <see cref="IPoolable" /> scene instances grouped under a container node.
/// </summary>
public sealed class ObjectPool
{
    private readonly Stack<IPoolable> _available;
    private readonly PackedScene _prefab;
    private readonly Action<IGameObject> _returnCallback;

    public ObjectPool(PackedScene prefab, Node parent, int initialCapacity = PoolEntry.DefaultInitialCapacity)
    {
        ArgumentNullException.ThrowIfNull(prefab);
        ArgumentNullException.ThrowIfNull(parent);

        int capacity = Math.Max(1, initialCapacity);
        _prefab = prefab;
        _available = new Stack<IPoolable>(capacity);
        _returnCallback = ReturnObject;

        var container = new Node2D { UseParentMaterial = true };
        Container = container;

        IPoolable first = CreateNewInstance(out Node firstNode);
        ItemType = first.GetType();
        container.Name = $"{ItemType.Name}Pool";

        if (RoomSpawner.IsLoadingRoom || RoomSpawner.IsPopulating || !parent.IsInsideTree() || parent.IsNodeReady())
            parent.AddChild(container);
        else
            parent.CallDeferred(Node.MethodName.AddChild, container);

        StoreInactive(first, firstNode);
        for (var i = 1; i < capacity; i++)
        {
            IPoolable item = CreateNewInstance(out Node node);
            StoreInactive(item, node);
        }
    }

    public Type ItemType { get; }
    public int AvailableCount => _available.Count;
    public Node Container { get; }

    public IPoolable Rent(float x, float y, int? zIndex = null)
    {
        IPoolable item = _available.Count > 0 ? _available.Pop() : CreateAndAttachInstance();
        item.Position = new Vector2(x, y);
        item.SpawnPosition = item.Position;
        item.ActivateSelf();
        item.ResetForPool(zIndex);
        return item;
    }

    public T Rent<T>(float x, float y, int? zIndex = null) where T : Node2D, IPoolable =>
        (T)Rent(x, y, zIndex);

    public void Return(IPoolable item) => ReturnObject(item);

    private IPoolable CreateNewInstance(out Node node)
    {
        node = _prefab.Instantiate();
        if (node is not IPoolable item)
        {
            node.Free();
            throw new InvalidOperationException(
                $"Pool prefab '{_prefab.ResourcePath}' root node must implement {nameof(IPoolable)}.");
        }

        item.ReturnToPool = _returnCallback;
        return item;
    }

    private IPoolable CreateAndAttachInstance()
    {
        IPoolable item = CreateNewInstance(out Node node);
        Container.AddChild(node);
        return item;
    }

    private void StoreInactive(IPoolable item, Node node)
    {
        Container.AddChild(node);
        item.IsAlive = false;
        item.DeactivateSelf();
        _available.Push(item);
    }

    private void ReturnObject(IGameObject gameObject)
    {
        if (gameObject is not IPoolable item || item is { IsAlive: false, IsInactive: true }) return;

        item.IsAlive = false;
        if (Room.HasCurrent)
            Room.Current.UnregisterObject(item);
        item.DeactivateSelf();
        item.OnReturnedToPool();

        _available.Push(item);
    }
}
