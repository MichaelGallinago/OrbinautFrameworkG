using Framework.Camera;
using Framework.Core;
using Framework.Culling;
using Framework.GameObjects;
using Framework.Player;
using Framework.Rooms;
using Godot;

namespace Framework.Objects.StarPost;

[GameObject]
[Culler(CullAction.Reset)]
public sealed partial class StarPostNode : AnimatedSprite2D
{
    private const float LampOffsetY = -32f;
    private const float StarOffsetY = -50f;
    private const int StarCount = 4;
    private const int RingsForStars = 20;
    private const int StarZIndexOffset = 2;

    private int _index;
    private bool _initialized;

    [Export] private AudioStream _sound = null!;
    [Export] private StarPostLamp? _starPostLamp;
    [Export] private StarPostStar?[] _starNodes = [];

    public StarPostState State { get; private set; }

    [Export]
    public int Index
    {
        get => _index;
        set
        {
            _index = value;
            if (_initialized)
                RefreshState();
        }
    }

    public void Destroy()
    {
        for (var i = 0; i < _starNodes.Length; i++)
        {
            if (_starNodes[i] is { IsAlive: true } star && IsInstanceValid(star))
            {
                star.OwnerPost = null;
                star.Destroy();
            }

            _starNodes[i] = null;
        }

        if (_starPostLamp is { IsAlive: true } lamp && IsInstanceValid(lamp))
            lamp.Destroy();

        _starPostLamp = null;

        DestroyCore();
    }

    public void ReCreate() => RefreshState();

    public void EarlyUpdatePost()
    {
        if (State != StarPostState.Idle) return;
        PlayerNode? player = Room.Current.GetPlayer(0);
        if (player is null || player.IsControlDisabled) return;
        if (!IsPlayerTouching(player)) return;

        Game game = Game.Current;
        SaveCheckpoint(game);

        State = StarPostState.Active;
        Animator.Clear(1);
        _starPostLamp?.StartRotation();

        if (game.Session.PlayerRings >= RingsForStars)
            SpawnBonusStars();

        game.Audio?.PlaySfx(_sound);
    }

    public override void _Ready()
    {
        if (_initialized) return;
        _initialized = true;

        Animator.SetFrames(SpriteFrames);
        Animator.Clear(1);


        if (_starPostLamp is not null)
        {
            _starPostLamp.Position = new Vector2(0, LampOffsetY);
            _starPostLamp.SpawnPosition = _starPostLamp.Position;
            _starPostLamp.ZAsRelative = true;
            _starPostLamp.ZIndex = 1;
            _starPostLamp.ActivateSelf();
        }

        foreach (StarPostStar? star in _starNodes)
            if (star is not null && IsInstanceValid(star))
                star.DeactivateSelf();

        RefreshState();
    }

    public void NotifyStarDestroyed(StarPostStar star)
    {
        for (var i = 0; i < _starNodes.Length; i++)
        {
            if (!ReferenceEquals(_starNodes[i], star)) continue;
            _starNodes[i] = null;
            break;
        }
    }

    private void RefreshState()
    {
        Game game = Game.Current;
        CheckpointData? checkpoint = game.Session.Checkpoint;
        State = checkpoint is not null && checkpoint.Value.Index >= _index
            ? StarPostState.Active
            : StarPostState.Idle;

        Animator.Clear(1);

        if (State == StarPostState.Active)
            _starPostLamp?.Activate();
        else
            _starPostLamp?.Reset();
    }

    private bool IsPlayerTouching(PlayerNode player)
    {
        Rect2 boundingBox = GetBoundingBox();
        var playerX = (int)MathF.Floor(player.Position.X);
        var playerY = (int)MathF.Floor(player.Position.Y);

        return playerX >= MathF.Floor(boundingBox.Position.X) &&
               playerY >= MathF.Floor(boundingBox.Position.Y) &&
               playerX <= MathF.Floor(boundingBox.End.X) - 1 &&
               playerY <= MathF.Floor(boundingBox.End.Y) - 1;
    }

    private void SaveCheckpoint(Game game)
    {
        ViewData? viewData = Room.Current.GetView()?.Data;
        float viewTop = viewData?.TopBound ?? 0f;
        float viewBottom = viewData?.BottomBound ?? 0f;
        float viewLeft = viewData?.LeftBound ?? 0f;
        float viewRight = viewData?.RightBound ?? 0f;

        game.Session.Checkpoint = new CheckpointData(
            Position.X, Position.Y, game.FrameCounter,
            viewTop, viewBottom, viewLeft, viewRight,
            Index);
    }

    private void SpawnBonusStars()
    {
        Node? parent = GetParent();
        if (_starNodes.Length != StarCount || parent is null) return;

        for (var i = 0; i < StarCount; i++)
        {
            StarPostStar? star = _starNodes[i];
            if (star is null || !IsInstanceValid(star)) continue;

            star.OwnerPost = this;
            star.Reparent(parent);
            star.Position = new Vector2(Position.X, Position.Y + StarOffsetY);
            star.StarIndex = i;
            star.ZAsRelative = true;
            star.ZIndex = ZIndex + StarZIndexOffset;
            star.ActivateSelf();
        }
    }
}
