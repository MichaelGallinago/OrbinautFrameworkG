using Framework.GameObjects;
using Framework.Player;
using Framework.Rooms;
using Godot;

namespace Framework.Objects.Solid;

public sealed class SolidBody(IGameObject owner, bool balance = true, float[]? offsets = null)
{
    private Rect2 _cachedBounds;
    private int _cachedBoundsFrame = int.MinValue;
    private Vector2 _cachedBoundsPosition;

    public IGameObject Owner { get; } = owner;
    public float[] Offsets { get; set; } = offsets ?? [];
    public bool Balance { get; set; } = balance;
    public bool[] Push { get; } = new bool[Room.PlayerMaxCount];
    public SolidTouch[] Touch { get; } = new SolidTouch[Room.PlayerMaxCount];

    /// <summary>
    ///     Owner X position captured before movement, used to compute horizontal carry delta.
    /// </summary>
    public float PreviousX { get; set; }

    /// <summary>
    ///     Captures the owner's current X position before movement.
    /// </summary>
    public void CapturePreviousX() => PreviousX = Owner.Position.X;

    public void Resolve(PlayerNode player, SolidType type)
    {
        int playerIndex = player.PlayerIndex;

        Touch[playerIndex] = SolidTouch.None;
        Push[playerIndex] = false;

        if (!player.IsInteractable) return;

        Game game = Game.Current;
        Rect2 bounds = GetCachedBounds(playerIndex, game.FrameCounter, Owner.Position);
        var context = SolidContext.Create(this, player, type, game, bounds);

        if (player.OnObject == Owner)
        {
            context.MovePlayerAlongSolid();
            return;
        }

        if (type < SolidType.Top)
        {
            context.HandleSolidCollision();
            return;
        }

        if (player.VelocityY >= 0f)
            context.HandleTopOnlyCollision();
    }

    /// <summary>
    ///     Returns the owner's bounding box, reusing the cached value for subsequent players on the same frame and position.
    /// </summary>
    public Rect2 GetCachedBounds(int playerIndex, int frameCounter, Vector2 ownerPosition)
    {
        if (playerIndex > 0 && _cachedBoundsFrame == frameCounter && _cachedBoundsPosition == ownerPosition)
            return _cachedBounds;

        Rect2 bounds = Owner.GetBoundingBox();
        _cachedBoundsFrame = frameCounter;
        _cachedBoundsPosition = ownerPosition;
        _cachedBounds = bounds;
        return bounds;
    }
}
