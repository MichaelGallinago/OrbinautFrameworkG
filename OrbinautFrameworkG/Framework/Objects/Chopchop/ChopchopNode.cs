using Framework.Animations;
using Framework.Objects.Bubble;
using Framework.Player;
using Framework.Rooms;
using Godot;

namespace Framework.Objects.Chopchop;

[AutoAnimate]
public sealed partial class ChopchopNode : Enemy
{
    private const int DefaultMoveTimer = 512;
    private const int DefaultBubbleTimer = 80;
    private const int WaitDuration = 16;
    private const int WaitFrameDuration = 5;
    private const float RoamSpeed = 0.25f;
    private const float BubbleOffsetX = 20f;
    private const float BubbleOffsetY = 6f;
    private const float MinAlertDistanceX = 32f;
    private const float MaxAlertDistanceX = 160f;
    private const float AlertOffsetY = 32f;
    private const float AlertRangeY = 64f;
    private const float ChargeVelocityX = -2f;
    private const float ChargeOffsetY = 16f;
    private const float ChargeRangeY = 32f;
    private const float ChargeVelocityY = 0.5f;

    private int _bubbleTimer = DefaultBubbleTimer;
    private int _moveTimer = DefaultMoveTimer;
    private Vector2 _spawnScale = Vector2.One;
    private ChopchopState _state = ChopchopState.Roam;
    private float _velocityX;
    private float _velocityY;

    [Export] private PackedScene _bubblePrefab = null!;

    public override void _Ready()
    {
        _spawnScale = Scale;

        _velocityX = RoamSpeed * (Scale.X < 0f ? -1f : 1f);
        _velocityY = 0f;
    }

    public override void ReCreate()
    {
        Position = SpawnPosition;
        Scale = _spawnScale;
        _state = ChopchopState.Roam;
        _moveTimer = DefaultMoveTimer;
        _bubbleTimer = DefaultBubbleTimer;
        _velocityX = RoamSpeed * (Scale.X < 0f ? -1f : 1f);
        _velocityY = 0f;

        if (SpriteFrames is not null)
            Animator.SetFrames(SpriteFrames);
    }

    public override void EarlyUpdatePost()
    {
        base.EarlyUpdatePost();
        if (!IsAlive) return;

        Game game = Game.Current;
        float stepScale = game.StepScale;

        switch (_state)
        {
            case ChopchopState.Roam: UpdateRoam(game, stepScale); break;
            case ChopchopState.Wait: UpdateWait(game); break;
            case ChopchopState.Charge: UpdateCharge(stepScale); break;
        }
    }

    private void UpdateRoam(Game game, float stepScale)
    {
        if (game.AdvanceBaseStep && --_bubbleTimer == 0)
        {
            _bubbleTimer = DefaultBubbleTimer;
            float direction = Scale.X < 0f ? -1f : 1f;
            float spawnX = Position.X + BubbleOffsetX * direction;
            float spawnY = Position.Y + BubbleOffsetY;
            BubbleNode bubble = Room.Current.SpawnObject<BubbleNode>(_bubblePrefab, spawnX, spawnY);
            bubble.Type = BubbleType.Small;
        }

        if (game.AdvanceBaseStep && --_moveTimer < 0)
        {
            _moveTimer = DefaultMoveTimer;
            _velocityX *= -1f;
            Scale = new Vector2(-Scale.X, Scale.Y);
        }

        Position = new Vector2(
            Position.X + _velocityX * stepScale,
            Position.Y);

        PlayerNode? player = GetNearestPlayer();
        if (player is null) return;

        float distanceX = MathF.Floor(Position.X) - MathF.Floor(player.Position.X);
        float distanceY = MathF.Floor(Position.Y) - MathF.Floor(player.Position.Y);
        float absoluteDistanceX = MathF.Abs(distanceX);

        if (absoluteDistanceX is < MinAlertDistanceX or >= MaxAlertDistanceX ||
            MathF.Abs(distanceY) + AlertOffsetY >= AlertRangeY ||
            MathF.Sign(_velocityX) == MathF.Sign(distanceX)) return;

        _state = ChopchopState.Wait;
        _moveTimer = WaitDuration;
        _velocityX = 0f;

        if (SpriteFrames is not null)
            Animator.Start(SpriteFrames, 1, 0, WaitFrameDuration);
    }

    private void UpdateWait(Game game)
    {
        if (!game.AdvanceBaseStep || --_moveTimer >= 0) return;

        PlayerNode? target = GetNearestPlayer();
        if (target is null) return;

        float distanceX = MathF.Floor(Position.X) - MathF.Floor(target.Position.X);
        float distanceY = MathF.Floor(Position.Y) - MathF.Floor(target.Position.Y);

        _velocityX = MathF.Sign(distanceX) * ChargeVelocityX;
        if (MathF.Abs(distanceY) + ChargeOffsetY >= ChargeRangeY)
            _velocityY = ChargeVelocityY;

        _state = ChopchopState.Charge;
        Scale = new Vector2(MathF.Sign(_velocityX), Scale.Y);
    }

    private void UpdateCharge(float stepScale) => Position = new Vector2(
        Position.X + _velocityX * stepScale,
        Position.Y + _velocityY * stepScale);
}
