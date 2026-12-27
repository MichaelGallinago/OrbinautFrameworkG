using System.Runtime.CompilerServices;
using Framework.Animations;
using Framework.GameObjects;
using Framework.Rooms;
using Framework.Utilities;
using Godot;

namespace Framework.Culling;

public sealed class Culler
{
    private readonly int _frameStart;
    private readonly IGameObject _instance;
    private readonly Vector2 _scaleStart;
    private readonly bool _visibleStart;
    private readonly bool _zAsRelativeStart;
    private readonly int _zIndexStart;
    private int _cachedSpawnXFloor;
    private int _cachedXFloor;
    private int _cachedYFloor;
    private Vector2 _lastPosition = new(float.NaN, float.NaN);
    private float _lastSpawnPositionX;
    private bool _resetOnLoad;

    /// <summary>
    ///     Creates a culler instance for this object.
    /// </summary>
    /// <param name="instance">The game object instance the culler operates on.</param>
    /// <param name="action">The culling action to apply when out of view.</param>
    public Culler(IGameObject instance, CullAction action)
    {
        _instance = instance;
        Action = action;
        _scaleStart = instance.Scale;
        _zIndexStart = instance.ZIndex;
        _zAsRelativeStart = instance.ZAsRelative;
        _visibleStart = instance.Visible;
        _frameStart = instance.Animator?.Frame ?? 0;
        instance.Culler = this;
        CacheSpawnPosition(instance.SpawnPosition.X);
        if (instance is { IsInactive: false, IsAlive: true } && Room.HasCurrent)
            Room.Current.RegisterCuller(this);
    }

    /// <summary>
    ///     Culling action applied when out of view.
    /// </summary>
    public CullAction Action { get; set; }

    /// <summary>
    ///     Invalidates the cached spawn position floor so it is recomputed on next run.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void InvalidateSpawnPosition() => _lastSpawnPositionX = float.NaN;

    /// <summary>
    ///     Evaluates visibility across all active culling views and applies the culling action.
    /// </summary>
    public void Run(in CullingView[] views, int viewCount)
    {
        CullAction action = Action;
        if (action == CullAction.None || !_instance.IsAlive) return;

        if (_resetOnLoad)
        {
            _resetOnLoad = false;
            RestoreStartState();
            _instance.ReCreate();
            return;
        }

        if (IsInAnyView(views, viewCount, action)) return;

        ApplyCullAction(action);
    }

    private bool IsInAnyView(CullingView[] views, int viewCount, CullAction action)
    {
        UpdateCachedPosition();
        int x = _cachedXFloor;
        int y = _cachedYFloor;

        if (action == CullAction.Destroy)
        {
            for (var i = 0; i < viewCount; i++)
                if (IsInDestroyView(in views[i], x, y))
                    return true;

            return false;
        }

        int xStart = GetCachedSpawnX();
        for (var i = 0; i < viewCount; i++)
            if (IsInHorizontalView(in views[i], x, xStart))
                return true;

        return false;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool IsInDestroyView(in CullingView view, int x, int y)
    {
        int distanceY = y - view.CameraY + CullingConstants.RoundValue;
        return x >= view.Left && x < view.Right &&
               distanceY >= 0 && distanceY < view.Bottom - view.Top &&
               y < view.BottomBound;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool IsInHorizontalView(in CullingView view, int x, int xStart) =>
        (x >= view.Left && x < view.Right) || (xStart >= view.Left && xStart < view.Right);

    private void UpdateCachedPosition()
    {
        Vector2 position = _instance.Position;
        if (position.X.IsExactlyEqual(_lastPosition.X) && position.Y.IsExactlyEqual(_lastPosition.Y)) return;

        _lastPosition = position;
        _cachedXFloor = (int)MathF.Floor(position.X);
        _cachedYFloor = (int)MathF.Floor(position.Y);
    }

    private int GetCachedSpawnX()
    {
        if (float.IsNaN(_lastSpawnPositionX))
            CacheSpawnPosition(_instance.SpawnPosition.X);

        return _cachedSpawnXFloor;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void CacheSpawnPosition(float spawnX)
    {
        _lastSpawnPositionX = spawnX;
        _cachedSpawnXFloor = (int)MathF.Floor(spawnX);
    }

    private void ApplyCullAction(CullAction action)
    {
        switch (action)
        {
            case CullAction.Destroy:
                _instance.Destroy();
                break;

            case CullAction.Pause:
                _instance.DeactivateSelf();
                break;

            case CullAction.Reset:
                _resetOnLoad = true;
                _instance.Position = _instance.SpawnPosition;
                _instance.OnCulled();
                _instance.DeactivateSelf();
                break;
        }
    }

    private void RestoreStartState()
    {
        _instance.Scale = _scaleStart;
        _instance.ZIndex = _zIndexStart;
        _instance.ZAsRelative = _zAsRelativeStart;
        _instance.Visible = _visibleStart;

        Animator? animator = _instance.Animator;
        animator?.RestoreFrame(_frameStart);
    }
}
