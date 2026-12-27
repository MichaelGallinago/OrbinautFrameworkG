using System.Runtime.CompilerServices;
using Framework.Animations;
using Framework.Camera;
using Framework.Culling;
using Framework.Objects.Solid;
using Framework.Rooms;
using Framework.Utilities;
using Godot;

namespace Framework.GameObjects;

/// <summary>
///     State and logic shared by <see cref="Node2D" /> classes marked with <see cref="GameObjectAttribute" />.
///     Each generated partial class keeps one instance in a field (a struct, so no extra allocation) and
///     forwards to it. Generic methods take the object as <c>T : Node2D, IGameObject</c> and split it into
///     the two views locally, because both types declare members like <c>Visible</c>.
/// </summary>
public struct GameObjectCore
{
    private Vector2 _exactPosition;
    private Vector2 _pendingRenderPosition;
    private Vector2 _renderPosition;
    private bool _isAlive;
    private bool _isStopped;
    private bool _positionDirty;

    public bool PositionInitialized { get; private set; }

    public readonly Vector2 ExactPosition
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _exactPosition;
    }

    public Culler? Culler { get; set; }
    public SolidBody? Solid { get; private set; }
    public Action<IGameObject>? ReturnToPool { get; set; }
    public int DispatchOrder { get; set; }
    public bool HasGameObjectParent { get; set; }
    public readonly bool IsSolid => Solid is not null;

    public Vector2 SpawnPosition
    {
        get;
        set
        {
            field = value;
            Culler?.InvalidateSpawnPosition();
        }
    }

    public bool IsAlive
    {
        readonly get => _isAlive;
        set
        {
            _isAlive = value;
            UpdateCanDispatch();
        }
    }

    public bool IsStopped
    {
        readonly get => _isStopped;
        set
        {
            _isStopped = value;
            UpdateCanDispatch();
        }
    }

    public bool IsInactive { get; private set; }

    public bool CanDispatch
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get;
        private set;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void UpdateCanDispatch() => CanDispatch = _isAlive && !_isStopped && !IsInactive;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly Vector2 GetPosition(Node2D node)
    {
#if TOOLS
        if (EngineState.IsEditor) return node.Position;
#endif
        return PositionInitialized ? _exactPosition : node.Position;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void SetPosition(Node2D node, Vector2 value)
    {
#if TOOLS
        if (EngineState.IsEditor)
        {
            node.Position = value;
            return;
        }
#endif
        _exactPosition = value;
        Vector2 floored = value.Floor();
        if (PositionInitialized && floored == _renderPosition && !_positionDirty) return;

        if (PositionInitialized && Game.DeferNativeTransforms && Room.HasCurrent && node is IGameObject gameObject)
        {
            _pendingRenderPosition = floored;
            PositionInitialized = true;
            if (!_positionDirty)
            {
                _positionDirty = true;
                Room.Current.MarkTransformDirty(gameObject);
            }

            return;
        }

        node.Position = floored;
        _renderPosition = floored;
        _pendingRenderPosition = floored;
        PositionInitialized = true;
        _positionDirty = false;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void EnsurePosition(Node2D node)
    {
#if TOOLS
        if (EngineState.IsEditor) return;
#endif
        if (PositionInitialized) return;

        _exactPosition = node.Position;
        _renderPosition = _exactPosition.Floor();
        _pendingRenderPosition = _renderPosition;
        node.Position = _renderPosition;
        PositionInitialized = true;
        _positionDirty = false;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void SyncRenderPosition(Node2D node)
    {
        if (!PositionInitialized)
        {
            EnsurePosition(node);
            return;
        }

        if (!_positionDirty) return;

        _positionDirty = false;
        if (_pendingRenderPosition == _renderPosition) return;

        node.Position = _pendingRenderPosition;
        _renderPosition = _pendingRenderPosition;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly void EarlyUpdatePre() => Solid?.CapturePreviousX();

    public readonly void NotifyAnimatorChanged(IGameObject owner)
    {
        if (Room.HasCurrent)
            Room.Current.RefreshAnimatorStatus(owner);
    }

    public Culler CreateCuller(IGameObject owner, CullAction action) => Culler ??= new Culler(owner, action);

    public SolidBody CreateSolid(IGameObject owner, bool balance = true, float[]? offsets = null)
    {
        if (Solid is not null) return Solid;

        Solid = new SolidBody(owner, balance, offsets);
        if (Room.HasCurrent)
            Room.Current.RefreshSolidStatus(owner);
        return Solid;
    }

    public void EnterTree<T>(T self) where T : Node2D, IGameObject
    {
        EnsurePosition(self);
        RegisterOnEnter(self);
    }

    /// <summary>
    ///     Registers a root object with the game. Objects parented to another game object or to a pool are
    ///     registered later (on activation).
    /// </summary>
    public void RegisterOnEnter<T>(T self) where T : Node2D, IGameObject
    {
#if TOOLS
        if (EngineState.IsEditor) return;
#endif
        Node2D node = self;
        IGameObject gameObject = self;

        if (node.Material is null)
            node.UseParentMaterial = true;

        HasGameObjectParent = node.GetParent() is IGameObject;
        if (HasGameObjectParent || ReturnToPool is not null) return;

        IsAlive = true;
        SpawnPosition = GetPosition(node);
        if (Room.HasCurrent)
            Room.Current.RegisterObject(gameObject);
    }

    public void ExitTree<T>(T self) where T : Node2D, IGameObject
    {
        IsAlive = false;
        if (Room.HasCurrent)
            Room.Current.UnregisterObject(self);
    }

    public void Activate<T>(T self) where T : Node2D, IGameObject
    {
        Node2D node = self;
        IGameObject gameObject = self;

        _isAlive = true;
        IsInactive = false;
        UpdateCanDispatch();

        if (node.Material is null)
            node.UseParentMaterial = true;
        node.Visible = true;
        if (Room.HasCurrent)
        {
            Room.Current.RegisterObject(gameObject);
            Room.Current.ActivateObject(gameObject);
        }
    }

    public void Deactivate<T>(T self) where T : Node2D, IGameObject
    {
        if (IsInactive) return;

        Node2D node = self;
        IGameObject gameObject = self;

        IsInactive = true;
        UpdateCanDispatch();
        node.Visible = false;
        if (Room.HasCurrent)
            Room.Current.DeactivateObject(gameObject);
        if (!HasGameObjectParent) return;

        _isAlive = false;
        UpdateCanDispatch();
        if (Room.HasCurrent)
            Room.Current.UnregisterObject(gameObject);
    }

    public void Destroy<T>(T self) where T : Node2D, IGameObject
    {
        Node2D node = self;
        IGameObject gameObject = self;
        if (!GodotObject.IsInstanceValid(node)) return;

        if (ReturnToPool is not null)
        {
            ReturnToPool(gameObject);
            return;
        }

        if (!_isAlive)
        {
            if (!node.IsInsideTree())
                node.Free();
            return;
        }

        IsAlive = false;
        if (Room.HasCurrent)
            Room.Current.UnregisterObject(gameObject);
        node.Free();
    }

    /// <summary>
    ///     Whether a sprite of the given size centred at <paramref name="position" /> overlaps any visible view.
    /// </summary>
    public static bool IsDrawn(Vector2 position, Vector2 textureSize)
    {
        if (!Room.HasCurrent) return false;
        Room room = Room.Current;

        float halfWidth = textureSize.X * 0.5f;
        float halfHeight = textureSize.Y * 0.5f;

        for (var i = 0; i < CullingConstants.ViewCount; i++)
        {
            View? view = room.GetView(i);
            if (view is null || !view.Visible) continue;

            float left = view.FinalX;
            float top = view.FinalY;

            if (position.X + halfWidth - 1f >= left && position.X - halfWidth < left + view.Width &&
                position.Y + halfHeight - 1f >= top && position.Y - halfHeight < top + view.Height)
                return true;
        }

        return false;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Rect2 GetBoundingBox<T>(T self, BoundingBoxMode mode, Rect2 localBounds)
        where T : Node2D, IGameObject => mode switch
    {
        BoundingBoxMode.Fixed => new Rect2(((IGameObject)self).Position + localBounds.Position, localBounds.Size),
        BoundingBoxMode.ScaleX => SpriteBounds.ToWorldRect(((IGameObject)self).Position, localBounds,
            new Vector2(self.Scale.X, 1f)),
        BoundingBoxMode.ScaleXy => SpriteBounds.ToWorldRect(((IGameObject)self).Position, localBounds,
            self.Scale),
        _ => self.GetSpriteRect()
    };

    public static Rect2 GetAnimatedChildRect(
        Vector2 position, Vector2 scale, AnimatedSprite2D animated, ref TextureSizeCache sizeCache)
    {
        Texture2D? texture = animated.SpriteFrames?.GetFrameTexture(Animator.DefaultAnimationName, animated.Frame);
        if (texture is null) return SpriteBounds.Empty(position);

        Rect2 local = SpriteBounds.LocalRect(animated.Centered, animated.Offset, sizeCache.Get(texture));
        return SpriteBounds.ToWorldRect(position, local, animated.Position, scale * animated.Scale);
    }
}
