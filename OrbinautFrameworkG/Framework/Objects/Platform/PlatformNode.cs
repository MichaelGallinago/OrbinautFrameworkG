using Framework.Culling;
using Framework.GameObjects;
using Framework.Objects.ItemBox;
using Framework.Objects.Ring;
using Framework.Objects.Solid;
using Framework.Objects.Spring;
using Framework.Player;
using Framework.Rooms;
using Framework.Utilities;
using Godot;

namespace Framework.Objects.Platform;

[GameObject]
[Solid]
[Culler(CullAction.Reset)]
public sealed partial class PlatformNode : AnimatedSprite2D
{
    private const float WeightIncrement = 4f * MathG.AngleIncrement;
    private const float WeightMax = MathG.QuarterCircle;
    private const float SwayMultiplier = 4f;
    private const int FallWaitPlayer = 30;
    private const int FallDuration = 32;
    private const int SyncSearchTolerance = 16;

    private readonly List<IGameObject> _syncedObjects = [];

    private bool _outsideRoomBounds;
    private PlatformState _state = PlatformState.Move;
    private float _velocityY;
    private int _waitTimer;
    private float _weight;


    [Export] public PlatformTheme Theme { get; set; } = PlatformTheme.None;
    [Export] public PlatformType Type { get; set; } = PlatformType.Default;
    [Export] public float AngleOffset { get; set; }
    [Export] public float Radius { get; set; } = 64f;
    [Export] public float SpeedMultiplier { get; set; } = 1f;

    public void OnRoomStart()
    {
        Game game = Game.Current;

        FindSyncObjects();

        switch (_state)
        {
            case PlatformState.Move: UpdateMove(game); break;
            case PlatformState.Fall: UpdateFall(game); break;
        }

        UpdateSyncedObjects();
    }

    public void EarlyUpdatePost()
    {
        Game game = Game.Current;

        bool outsideRoomBounds = IsOutsideRoomBounds();
        if (outsideRoomBounds && !_outsideRoomBounds)
            FindSyncObjects();
        _outsideRoomBounds = outsideRoomBounds;

        switch (_state)
        {
            case PlatformState.Move: UpdateMove(game); break;
            case PlatformState.Fall: UpdateFall(game); break;
        }

        UpdateSyncedObjects();
    }

    public void ReCreate()
    {
        ReCreateCore();
        _state = PlatformState.Move;
        _waitTimer = 0;
        _weight = 0f;
        _velocityY = 0f;
        _outsideRoomBounds = false;

        SpriteFrames? frames = SpriteFrames;
        if (frames is OriginSpriteFrames origin)
            Offset = origin.CenterOffset;
    }

    public void OnCulled()
    {
        int count = _syncedObjects.Count;
        for (var i = 0; i < count; i++)
        {
            IGameObject syncedObject = _syncedObjects[i];
            if (!syncedObject.IsAlive) continue;
            syncedObject.Position = syncedObject.SpawnPosition;
        }
    }

    public override void _Ready()
    {
        SpriteFrames? frames = SpriteFrames;
        if (frames is not null)
        {
            if (frames is OriginSpriteFrames origin)
                Offset = origin.CenterOffset;
            Animator.Start(frames, 0, 0, 1);
        }

        _outsideRoomBounds = IsOutsideRoomBounds();
        if (_outsideRoomBounds)
            FindSyncObjects();
    }

    private bool IsOutsideRoomBounds()
    {
        if (!Room.HasCurrent) return false;
        Vector2 position = Position;
        return position.X < 0f || position.X >= Room.Current.RoomWidth ||
               position.Y < 0f || position.Y >= Room.Current.RoomHeight;
    }

    private void UpdateMove(Game game)
    {
        if (!Room.HasCurrent) return;
        Room room = Room.Current;
        bool foundPlayer = HasStandingPlayer(room);
        UpdateSwayWeight(foundPlayer, game.StepScale);

        Vector2 basePosition = ComputeBasePosition(game, foundPlayer);
        Position = new Vector2(basePosition.X, basePosition.Y + MathG.Sin(_weight) * SwayMultiplier);

        ApplyTopSolidToPlayers(room);
    }

    private bool HasStandingPlayer(Room room)
    {
        foreach (PlayerNode player in room.Players)
            if (player.OnObject == this)
                return true;

        return false;
    }

    private void UpdateSwayWeight(bool foundPlayer, float stepScale)
    {
        float increment = WeightIncrement * stepScale;
        _weight = foundPlayer
            ? MathF.Min(_weight + increment, WeightMax)
            : MathF.Max(_weight - increment, 0f);
    }

    private Vector2 ComputeBasePosition(Game game, bool foundPlayer)
    {
        float oscillationAngle = game.OscillationAngle * SpeedMultiplier + AngleOffset;

        switch (Type)
        {
            case PlatformType.Default: return new Vector2(Position.X, SpawnPosition.Y);

            case PlatformType.Horizontal:
                return new Vector2(
                    MathG.OscillateX(SpawnPosition.X, oscillationAngle, Radius),
                    SpawnPosition.Y);

            case PlatformType.Vertical:
                return new Vector2(
                    Position.X,
                    MathG.OscillateY(SpawnPosition.Y, oscillationAngle - MathG.QuarterCircle, Radius));

            case PlatformType.Circular:
                return new Vector2(
                    MathG.OscillateX(SpawnPosition.X, oscillationAngle, Radius),
                    MathG.OscillateY(SpawnPosition.Y, oscillationAngle - MathF.PI, Radius));

            case PlatformType.Fall:
                if (_waitTimer == 0)
                {
                    if (foundPlayer)
                        _waitTimer = FallWaitPlayer;
                }
                else if (game.AdvanceBaseStep && --_waitTimer == 0)
                {
                    _state = PlatformState.Fall;
                    _waitTimer = FallDuration;
                }

                return new Vector2(Position.X, SpawnPosition.Y);

            default:
                return Position;
        }
    }

    private void ApplyTopSolidToPlayers(Room room)
    {
        foreach (PlayerNode player in room.Players)
            Solid.Resolve(player, SolidType.Top);
    }

    private void UpdateFall(Game game)
    {
        float stepScale = game.StepScale;

        if (game.AdvanceBaseStep && --_waitTimer == 0)
            foreach (PlayerNode player in Room.Current.Players)
                if (player.ReleaseFromSolid(this))
                    player.VelocityY = _velocityY;

        float nextVelocityY = _velocityY + Game.GlobalGravity * stepScale;
        float positionY = Position.Y + MathG.StepDeltaLagging(_velocityY, nextVelocityY, stepScale);
        Position = new Vector2(Position.X, positionY);
        _velocityY = nextVelocityY;

        if (_waitTimer > 0)
            CollideWithPlayers();
    }

    private void CollideWithPlayers()
    {
        foreach (PlayerNode player in Room.Current.Players)
            Solid.Resolve(player, SolidType.TopNoLand);
    }

    private void FindSyncObjects()
    {
        Rect2 bounds = GetBoundingBox();
        float left = MathF.Floor(bounds.Position.X);
        float top = MathF.Floor(bounds.Position.Y) - SyncSearchTolerance;
        float right = MathF.Floor(bounds.End.X) - 1f;
        float bottom = MathF.Floor(bounds.End.Y) - 1f;

        List<IGameObject> objects = Room.Current.GetObjects();
        foreach (IGameObject syncedObject in objects)
        {
            if (syncedObject == this ||
                syncedObject is not (RingNode or ItemBoxNode or SpringNode) ||
                !syncedObject.IsAlive ||
                syncedObject.ReturnToPool is not null ||
                _syncedObjects.Contains(syncedObject)) continue;

            Vector2 position = syncedObject.Position;
            if (position.X >= left && position.X <= right &&
                position.Y >= top && position.Y <= bottom)
                _syncedObjects.Add(syncedObject);
        }
    }

    private void UpdateSyncedObjects()
    {
        if (_syncedObjects.Count == 0) return;

        float deltaX = Position.X - SpawnPosition.X;
        float deltaY = Position.Y - SpawnPosition.Y;

        for (int i = _syncedObjects.Count - 1; i >= 0; i--)
        {
            IGameObject syncedObject = _syncedObjects[i];
            if (!syncedObject.IsAlive)
            {
                int last = _syncedObjects.Count - 1;
                _syncedObjects[i] = _syncedObjects[last];
                _syncedObjects.RemoveAt(last);
                continue;
            }

            if (syncedObject is ItemBoxNode { State: not ItemBoxState.Idle }) continue;

            syncedObject.Position = new Vector2(
                syncedObject.SpawnPosition.X + deltaX,
                syncedObject.SpawnPosition.Y + deltaY);
        }
    }
}
