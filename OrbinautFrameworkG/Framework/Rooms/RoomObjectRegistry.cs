using Framework.Background;
using Framework.Core;
using Framework.Culling;
using Framework.GameObjects;
using Framework.Objects.Capsule;
using Framework.Objects.LevelBound;
using Framework.Objects.SignPost;
using Framework.Objects.Transition;
using Framework.Objects.Water;
using Godot;

namespace Framework.Rooms;

/// <summary>
///     Manages room object registration, active/inactive/stopped state lists, and step phase dispatch.
/// </summary>
public sealed class RoomObjectRegistry(RoomCullingController culling)
{
    private readonly List<IGameObject> _activeAnimators = [];
    private readonly DispatchList _activeObjects = new();
    private readonly List<IGameObject> _dirtyTransforms = [];
    private readonly DispatchList _earlyPostNonSolids = new();
    private readonly DispatchList _earlyPostSolids = new();
    private readonly DispatchList _earlyPre = new();
    private readonly List<IGameObject> _inactiveObjects = [];
    private readonly DispatchList _latePost = new();
    private readonly DispatchList _latePre = new();
    private readonly HashSet<IGameObject> _objectSet = new(ReferenceEqualityComparer.Instance);
    private readonly List<IGameObject> _objects = [];
    private readonly List<IGameObject> _stoppedObjects = [];

    private IGameObject[] _dispatch = [];
    private IGameObject[] _dispatchInactive = [];
    private int _lastDispatchCount;
    private int _lastInactiveDispatchCount;

    private int _nextDispatchOrder;
    private int _waterFlashCount;

    public int ObjectCount => _objects.Count;
    public int ActiveObjectCount => _activeObjects.Count;
    public bool HasWaterFlash { get; set; }
    public SignPostNode? SignPost { get; private set; }
    public TransitionSave? TransitionSave { get; set; }
    public CapsuleNode? Capsule { get; private set; }

    public void Register(IGameObject gameObject, GameState currentState)
    {
        if (!_objectSet.Add(gameObject)) return;

        _objects.Add(gameObject);
        if (gameObject.DispatchOrder == 0)
            gameObject.DispatchOrder = ++_nextDispatchOrder;

        if (gameObject.IsInactive)
        {
            DispatchList.InsertSorted(_inactiveObjects, gameObject, gameObject.DispatchOrder);
        }
        else
        {
            InsertActive(gameObject);
            if (currentState != GameState.Normal && gameObject.MaxAllowedGameState < currentState)
            {
                gameObject.IsStopped = true;
                _stoppedObjects.Add(gameObject);
            }
        }

        UpdateTrackedObject(gameObject, true);
    }

    public void Unregister(IGameObject gameObject)
    {
        if (!_objectSet.Remove(gameObject)) return;

        _objects.Remove(gameObject);
        if (gameObject.IsStopped)
        {
            gameObject.IsStopped = false;
            _stoppedObjects.Remove(gameObject);
        }

        RemoveActive(gameObject);
        DispatchList.RemoveSorted(_inactiveObjects, gameObject, gameObject.DispatchOrder);
        UpdateTrackedObject(gameObject, false);
    }

    public void Activate(IGameObject gameObject, GameState currentState)
    {
        DispatchList.RemoveSorted(_inactiveObjects, gameObject, gameObject.DispatchOrder);
        if (!_objectSet.Contains(gameObject) || !InsertActive(gameObject)) return;

        if (currentState == GameState.Normal || gameObject.IsStopped ||
            gameObject.MaxAllowedGameState >= currentState) return;

        gameObject.IsStopped = true;
        _stoppedObjects.Add(gameObject);
    }

    public void Deactivate(IGameObject gameObject)
    {
        if (gameObject.IsStopped)
        {
            gameObject.IsStopped = false;
            _stoppedObjects.Remove(gameObject);
        }

        RemoveActive(gameObject);
        if (_objectSet.Contains(gameObject))
            DispatchList.InsertSorted(_inactiveObjects, gameObject, gameObject.DispatchOrder);
    }

    public void ClearLevelData()
    {
        Capsule = null;
        SignPost = null;
    }

    public IGameObject GetObject(int index) => _objects[index];

    public IGameObject GetActiveObject(int index) => _activeObjects[index];

    public List<IGameObject> GetObjects() => [.. _objects];

    public void ClearBackgrounds()
    {
        int count = _objects.Count;
        if (count == 0) return;

        DispatchList.PopulateSnapshotBuffer(_objects, count, ref _dispatch, ref _lastDispatchCount);
        try
        {
            for (int i = count - 1; i >= 0; i--)
                if (_dispatch[i] is Parallax parallax)
                    parallax.Destroy();
        }
        finally
        {
            Array.Clear(_dispatch, 0, count);
            _lastDispatchCount = 0;
        }
    }

    public void NotifyRoomStart()
    {
        int count = _objects.Count;
        DispatchList.PopulateSnapshotBuffer(_objects, count, ref _dispatch, ref _lastDispatchCount);
        try
        {
            for (var i = 0; i < count; i++)
            {
                IGameObject gameObject = _dispatch[i];
                if (gameObject.IsAlive && (gameObject.ActivePhases & StepPhases.OnRoomStart) != 0)
                    gameObject.OnRoomStart();
            }
        }
        finally
        {
            Array.Clear(_dispatch, 0, count);
            _lastDispatchCount = 0;
        }
    }

    public void MarkTransformDirty(IGameObject gameObject) => _dirtyTransforms.Add(gameObject);

    /// <summary>
    ///     Synchronises render positions for all objects marked dirty since the last flush, then clears the dirty list.
    /// </summary>
    public void FlushDirtyTransforms()
    {
        int count = _dirtyTransforms.Count;
        if (count == 0) return;

        for (var i = 0; i < count; i++)
        {
            IGameObject gameObject = _dirtyTransforms[i];
            if (gameObject is Node2D node && GodotObject.IsInstanceValid(node))
                gameObject.SyncRenderPosition();
        }

        _dirtyTransforms.Clear();
    }

    public void ClearDirtyTransforms() => _dirtyTransforms.Clear();

    /// <summary>
    ///     Synchronises render frames for all active, alive animators.
    /// </summary>
    public void SyncRenderState()
    {
        int count = _activeAnimators.Count;
        for (var i = 0; i < count; i++)
        {
            IGameObject gameObject = _activeAnimators[i];
            if (!gameObject.IsAlive || gameObject.IsInactive) continue;
            gameObject.ActiveAnimator?.SyncRenderFrame();
        }
    }

    public void UpdateAnimators()
    {
        int count = _activeAnimators.Count;
        for (var i = 0; i < count; i++)
        {
            IGameObject gameObject = _activeAnimators[i];
            if (!gameObject.CanDispatch) continue;

            gameObject.ActiveAnimator?.Update();
        }
    }

    public void ActivateRegion(int x, int y, int width, int height)
    {
        int count = _inactiveObjects.Count;
        if (count == 0) return;

        DispatchList.PopulateSnapshotBuffer(_inactiveObjects, count, ref _dispatchInactive,
            ref _lastInactiveDispatchCount);
        try
        {
            for (var i = 0; i < count; i++)
            {
                IGameObject gameObject = _dispatchInactive[i];
                if (!gameObject.IsAlive || !gameObject.IsInactive || gameObject.HasGameObjectParent) continue;

                var positionX = (int)Math.Floor(gameObject.Position.X);
                if (gameObject is LevelBoundNode or SignPostNode)
                {
                    if (positionX >= x && positionX < x + width)
                        gameObject.ActivateSelf();
                    continue;
                }

                var positionY = (int)Math.Floor(gameObject.Position.Y);
                if (positionX >= x && positionX < x + width && positionY >= y && positionY < y + height)
                    gameObject.ActivateSelf();
            }
        }
        finally
        {
            Array.Clear(_dispatchInactive, 0, count);
            _lastInactiveDispatchCount = 0;
        }
    }

    public void StopObjects(GameState state)
    {
        foreach (IGameObject gameObject in _activeObjects.GetSnapshot())
        {
            if (!gameObject.IsAlive || gameObject.IsStopped || gameObject.IsInactive) continue;
            if (gameObject.MaxAllowedGameState >= state) continue;

            gameObject.IsStopped = true;
            _stoppedObjects.Add(gameObject);
        }
    }

    public void RestoreStoppedObjects()
    {
        int count = _stoppedObjects.Count;
        if (count == 0) return;

        for (var i = 0; i < count; i++)
            _stoppedObjects[i].IsStopped = false;

        _stoppedObjects.Clear();
    }

    public void EarlyUpdatePre()
    {
        foreach (IGameObject gameObject in _earlyPre.GetSnapshot())
            if (gameObject is { IsAlive: true, IsInactive: false })
                gameObject.EarlyUpdatePre();
    }

    public void EarlyUpdatePost()
    {
        foreach (IGameObject gameObject in _earlyPostNonSolids.GetSnapshot())
            if (gameObject.CanDispatch)
                gameObject.EarlyUpdatePost();

        foreach (IGameObject solid in _earlyPostSolids.GetSnapshot())
            if (solid.CanDispatch)
                solid.EarlyUpdatePost();
    }

    public void LateUpdatePre()
    {
        foreach (IGameObject gameObject in _latePre.GetSnapshot())
            if (gameObject.CanDispatch)
                gameObject.LateUpdatePre();
    }

    public void LateUpdatePost()
    {
        foreach (IGameObject gameObject in _latePost.GetSnapshot())
            if (gameObject is { IsAlive: true, IsInactive: false })
                gameObject.LateUpdatePost();
    }

    public static void PopulateVersionedBuffer<T>(
        List<T> source, int count, int version, ref T[] buffer, ref int lastCount, ref int lastVersion)
        where T : class =>
        DispatchList.PopulateVersionedBuffer(source, count, version, ref buffer, ref lastCount, ref lastVersion);

    public void RefreshSolidStatus(IGameObject gameObject)
    {
        if (!_objectSet.Contains(gameObject) || gameObject.IsInactive) return;

        bool hasEarlyPost = (gameObject.ActivePhases & StepPhases.EarlyUpdatePost) != 0;
        if (gameObject.IsSolid)
        {
            _earlyPre.Add(gameObject);
            if (!hasEarlyPost) return;
            _earlyPostNonSolids.Remove(gameObject);
            _earlyPostSolids.Add(gameObject);
        }
        else
        {
            if ((gameObject.ActivePhases & StepPhases.EarlyUpdatePre) == 0)
                _earlyPre.Remove(gameObject);
            if (!hasEarlyPost) return;
            _earlyPostSolids.Remove(gameObject);
            _earlyPostNonSolids.Add(gameObject);
        }
    }

    /// <summary>
    ///     Updates animator dispatch registration after an object's <see cref="IGameObject.ActiveAnimator" /> is
    ///     created, replaced, or cleared while active.
    /// </summary>
    public void RefreshAnimatorStatus(IGameObject gameObject)
    {
        if (!_objectSet.Contains(gameObject) || gameObject.IsInactive) return;

        if (gameObject.ActiveAnimator is not null)
            DispatchList.InsertSorted(_activeAnimators, gameObject, gameObject.DispatchOrder);
        else
            DispatchList.RemoveSorted(_activeAnimators, gameObject, gameObject.DispatchOrder);
    }

    private bool InsertActive(IGameObject gameObject)
    {
        if (!_activeObjects.Add(gameObject)) return false;

        StepPhases phases = gameObject.ActivePhases;
        bool isSolid = gameObject.IsSolid;

        if ((phases & StepPhases.EarlyUpdatePre) != 0 || isSolid)
            _earlyPre.Add(gameObject);

        if ((phases & StepPhases.EarlyUpdatePost) != 0)
        {
            if (isSolid)
                _earlyPostSolids.Add(gameObject);
            else
                _earlyPostNonSolids.Add(gameObject);
        }

        if ((phases & StepPhases.LateUpdatePre) != 0)
            _latePre.Add(gameObject);

        if ((phases & StepPhases.LateUpdatePost) != 0)
            _latePost.Add(gameObject);

        if (gameObject.ActiveAnimator is not null)
            DispatchList.InsertSorted(_activeAnimators, gameObject, gameObject.DispatchOrder);

        Culler? culler = gameObject.Culler;
        if (culler is not null)
            culling.RegisterCuller(culler);

        return true;
    }

    private void UpdateTrackedObject(IGameObject gameObject, bool registered)
    {
        switch (gameObject)
        {
            case WaterFlash:
                _waterFlashCount += registered ? 1 : -1;
                HasWaterFlash = _waterFlashCount > 0;
                break;
            case SignPostNode signPost when registered || ReferenceEquals(SignPost, signPost):
                SignPost = registered ? signPost : null;
                break;
            case TransitionSave transitionSave when registered || ReferenceEquals(TransitionSave, transitionSave):
                TransitionSave = registered ? transitionSave : null;
                break;
            case CapsuleNode capsule when registered || ReferenceEquals(Capsule, capsule):
                Capsule = registered ? capsule : null;
                break;
        }
    }

    private void RemoveActive(IGameObject gameObject)
    {
        _activeObjects.Remove(gameObject);

        StepPhases phases = gameObject.ActivePhases;
        bool isSolid = gameObject.IsSolid;

        if ((phases & StepPhases.EarlyUpdatePre) != 0 || isSolid)
            _earlyPre.Remove(gameObject);

        if ((phases & StepPhases.EarlyUpdatePost) != 0)
        {
            if (isSolid)
                _earlyPostSolids.Remove(gameObject);
            else
                _earlyPostNonSolids.Remove(gameObject);
        }

        if ((phases & StepPhases.LateUpdatePre) != 0)
            _latePre.Remove(gameObject);

        if ((phases & StepPhases.LateUpdatePost) != 0)
            _latePost.Remove(gameObject);

        if (_activeAnimators.Count > 0)
            DispatchList.RemoveSorted(_activeAnimators, gameObject, gameObject.DispatchOrder);

        Culler? culler = gameObject.Culler;
        if (culler is not null)
            culling.UnregisterCuller(culler);
    }
}
