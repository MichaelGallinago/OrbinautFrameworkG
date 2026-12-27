using Framework.Animations;
using Framework.Core;
using Framework.Culling;
using Framework.Objects.Solid;
using Godot;

namespace Framework.GameObjects;

public interface IGameObject
{
    GameState MaxAllowedGameState { get; set; }
    Animator? Animator { get; }
    Animator? ActiveAnimator { get; }
    StepPhases ActivePhases { get; }
    Culler? Culler { get; set; }
    SolidBody? Solid { get; }
    Vector2 SpawnPosition { get; set; }
    Action<IGameObject>? ReturnToPool { get; set; }

    bool IsAlive { get; set; }
    bool IsStopped { get; set; }
    bool IsInactive { get; }

    /// <summary>
    ///     Whether this object is alive, not stopped, and not inactive for dispatch execution.
    /// </summary>
    bool CanDispatch { get; }

    int DispatchOrder { get; set; }
    bool HasGameObjectParent { get; set; }
    bool IsSolid { get; }

    Vector2 Position { get; set; }
    Vector2 Scale { get; set; }
    float Rotation { get; set; }
    int ZIndex { get; set; }
    bool ZAsRelative { get; set; }
    bool Visible { get; set; }
    bool UseParentMaterial { get; set; }

    /// <summary>
    ///     Lifecycle update executed before Game's early update.
    /// </summary>
    void EarlyUpdatePre();

    /// <summary>
    ///     Lifecycle update executed after Game's early update.
    /// </summary>
    void EarlyUpdatePost();

    /// <summary>
    ///     Lifecycle update executed before Game's late update. Use for movement along paths.
    /// </summary>
    void LateUpdatePre();

    /// <summary>
    ///     Lifecycle update executed after Game's late update. Accessible by all objects including stopped ones.
    /// </summary>
    void LateUpdatePost();

    void ReCreate();
    void OnCulled();
    void OnRoomStart();
    void SyncRenderPosition();

    Animator CreateAnimator();
    Culler CreateCuller(CullAction action);
    SolidBody CreateSolid(bool balance = true, float[]? offsets = null);
    bool IsDrawn();
    Rect2 GetSpriteRect();
    Rect2 GetBoundingBox();
    void Destroy();
    void DeactivateSelf();
    void ActivateSelf();
    void QueueRedraw();

    Node? GetParent();
    bool IsInsideTree();
    void QueueFree();
}
