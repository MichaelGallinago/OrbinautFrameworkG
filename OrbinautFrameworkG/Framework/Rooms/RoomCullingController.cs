using Framework.Camera;
using Framework.Culling;

namespace Framework.Rooms;

/// <summary>
///     Manages room culling views, coarse region activation, and active culler dispatch.
/// </summary>
public sealed class RoomCullingController
{
    private readonly HashSet<Culler> _activeCullerSet = new(ReferenceEqualityComparer.Instance);
    private readonly List<Culler> _activeCullers = [];
    private readonly int[] _cullingCoarseBottomLast = new int[CullingConstants.ViewCount];
    private readonly int[] _cullingCoarseRightLast = new int[CullingConstants.ViewCount];
    private readonly int[] _cullingCoarseXLast = new int[CullingConstants.ViewCount];
    private readonly int[] _cullingCoarseYLast = new int[CullingConstants.ViewCount];
    private readonly CullingView[] _cullingViews = new CullingView[CullingConstants.ViewCount];

    private int _activeCullersVersion;
    private int _cullingViewCount;
    private Culler[] _dispatchActiveCullers = [];
    private int _lastActiveCullersDispatchCount;
    private int _lastActiveCullersDispatchVersion = -1;
    private bool _roomStartCullDone;

    public void ResetForRoomEnter()
    {
        for (var i = 0; i < CullingConstants.ViewCount; i++)
        {
            _cullingCoarseXLast[i] = -1;
            _cullingCoarseYLast[i] = -1;
            _cullingCoarseRightLast[i] = -1;
            _cullingCoarseBottomLast[i] = -1;
        }

        _roomStartCullDone = false;
    }

    public void SetCullingView(int index, CullingView view)
    {
        if (index is < 0 or >= CullingConstants.ViewCount) return;

        _cullingViews[index] = view;
        if (index + 1 > _cullingViewCount)
            _cullingViewCount = index + 1;
    }

    public CullingView GetCullingView(int index) =>
        index is >= 0 and < CullingConstants.ViewCount ? _cullingViews[index] : default;

    public void Invalidate(Room room, View?[] views, RoomObjectRegistry registry)
    {
        for (var i = 0; i < CullingConstants.ViewCount; i++)
        {
            _cullingCoarseXLast[i] = -1;
            _cullingCoarseYLast[i] = -1;
            _cullingCoarseRightLast[i] = -1;
            _cullingCoarseBottomLast[i] = -1;
            views[i]?.MarkCullingDirty();
        }

        RefreshViews(room, views);
        ActivateRegions(registry);
    }

    public void RefreshViews(Room room, View?[] views)
    {
        for (var i = 0; i < CullingConstants.ViewCount; i++)
        {
            View? view = views[i];
            if (view is null) continue;

            if (!view.Visible)
            {
                _cullingViews[i] = default;
                _cullingCoarseXLast[i] = -1;
                _cullingCoarseYLast[i] = -1;
                _cullingCoarseRightLast[i] = -1;
                _cullingCoarseBottomLast[i] = -1;
                continue;
            }

            view.SetCullingView(room);
        }
    }

    public void EnsureRoomStartCull(Room room, View?[] views)
    {
        if (_roomStartCullDone) return;

        RefreshViews(room, views);
        CullObjects();
        _roomStartCullDone = true;
    }

    public void RegisterCuller(Culler culler)
    {
        if (!_activeCullerSet.Add(culler)) return;
        _activeCullers.Add(culler);
        _activeCullersVersion++;
    }

    public void UnregisterCuller(Culler culler)
    {
        if (!_activeCullerSet.Remove(culler)) return;
        _activeCullers.Remove(culler);
        _activeCullersVersion++;
    }

    public void CullObjects()
    {
        int count = _activeCullers.Count;
        if (count == 0)
        {
            if (_lastActiveCullersDispatchCount <= 0) return;

            Array.Clear(_dispatchActiveCullers, 0, _lastActiveCullersDispatchCount);
            _lastActiveCullersDispatchCount = 0;
            _lastActiveCullersDispatchVersion = -1;
            return;
        }

        RoomObjectRegistry.PopulateVersionedBuffer(
            _activeCullers,
            count,
            _activeCullersVersion,
            ref _dispatchActiveCullers,
            ref _lastActiveCullersDispatchCount,
            ref _lastActiveCullersDispatchVersion);

        for (var i = 0; i < count; i++)
            _dispatchActiveCullers[i].Run(_cullingViews, _cullingViewCount);
    }

    public void ActivateRegions(RoomObjectRegistry registry)
    {
        int count = _cullingViewCount;
        for (var i = 0; i < count; i++)
        {
            CullingView view = _cullingViews[i];
            if (view.Right <= view.Left) continue;
            if (view.Left == _cullingCoarseXLast[i] &&
                view.Top == _cullingCoarseYLast[i] &&
                view.Right == _cullingCoarseRightLast[i] &&
                view.Bottom == _cullingCoarseBottomLast[i])
                continue;

            registry.ActivateRegion(view.Left, view.Top, view.Right - view.Left, view.Bottom - view.Top);

            _cullingCoarseXLast[i] = view.Left;
            _cullingCoarseYLast[i] = view.Top;
            _cullingCoarseRightLast[i] = view.Right;
            _cullingCoarseBottomLast[i] = view.Bottom;
        }
    }
}
