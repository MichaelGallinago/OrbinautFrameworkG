using Framework.GameObjects;

namespace Framework.Rooms;

/// <summary>
///     Ordered dispatch list and reusable snapshot buffer helpers for room object phase execution.
/// </summary>
public sealed class DispatchList
{
    private const int MinDispatchBufferSize = 64;

    private readonly List<IGameObject> _items = [];
    private IGameObject[] _buffer = [];
    private int _lastCount;
    private int _lastVersion = -1;
    private int _version;

    public int Count => _items.Count;
    public IGameObject this[int index] => _items[index];

    public bool Add(IGameObject gameObject)
    {
        if (!InsertSorted(_items, gameObject, gameObject.DispatchOrder)) return false;

        _version++;
        return true;
    }

    public bool Remove(IGameObject gameObject)
    {
        if (!RemoveSorted(_items, gameObject, gameObject.DispatchOrder)) return false;

        _version++;
        return true;
    }

    public ReadOnlySpan<IGameObject> GetSnapshot()
    {
        int count = _items.Count;
        if (count == 0) return ReadOnlySpan<IGameObject>.Empty;

        PopulateVersionedBuffer(_items, count, _version, ref _buffer, ref _lastCount, ref _lastVersion);
        return _buffer.AsSpan(0, count);
    }

    public static void PopulateVersionedBuffer<T>(
        List<T> source, int count, int version, ref T[] buffer, ref int lastCount, ref int lastVersion) where T : class
    {
        if (count > buffer.Length)
        {
            buffer = new T[Math.Max(count, Math.Max(MinDispatchBufferSize, buffer.Length * 2))];
            lastVersion = -1;
        }

        if (lastVersion == version) return;

        PopulateSnapshotBuffer(source, count, ref buffer, ref lastCount);
        lastVersion = version;
    }

    public static void PopulateSnapshotBuffer<T>(
        List<T> source, int count, ref T[] buffer, ref int lastCount) where T : class
    {
        if (count > buffer.Length)
            buffer = new T[Math.Max(count, Math.Max(MinDispatchBufferSize, buffer.Length * 2))];

        source.CopyTo(buffer, 0);
        if (lastCount > count)
            Array.Clear(buffer, count, lastCount - count);

        lastCount = count;
    }

    public static bool InsertSorted<T>(List<T> list, T item, int dispatchOrder) where T : IGameObject
    {
        int index = FindActiveInsertionIndex(list, dispatchOrder);
        if (index < list.Count && ReferenceEquals(list[index], item)) return false;

        list.Insert(index, item);
        return true;
    }

    public static bool RemoveSorted<T>(List<T> list, T item, int dispatchOrder) where T : IGameObject
    {
        int index = FindActiveInsertionIndex(list, dispatchOrder);
        if (index >= list.Count || !ReferenceEquals(list[index], item)) return false;

        list.RemoveAt(index);
        return true;
    }

    private static int FindActiveInsertionIndex<T>(List<T> list, int dispatchOrder) where T : IGameObject
    {
        var low = 0;
        int high = list.Count - 1;
        while (low <= high)
        {
            int middle = low + ((high - low) >> 1);
            int middleOrder = list[middle].DispatchOrder;
            if (middleOrder == dispatchOrder) return middle;
            if (middleOrder < dispatchOrder)
                low = middle + 1;
            else
                high = middle - 1;
        }

        return low;
    }
}
