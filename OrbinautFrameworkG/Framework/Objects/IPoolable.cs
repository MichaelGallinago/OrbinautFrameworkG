using Framework.GameObjects;

namespace Framework.Objects;

/// <summary>
///     Contract for game objects managed by an <see cref="ObjectPool" />.
/// </summary>
public interface IPoolable : IGameObject
{
    /// <summary>
    ///     Resets instance state when acquired from the pool.
    /// </summary>
    void ResetForPool(int? zIndex = null);

    /// <summary>
    ///     Resets pool-specific state after the instance has been returned.
    /// </summary>
    void OnReturnedToPool()
    {
    }
}
