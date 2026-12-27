using Framework.Collision;
using Framework.Culling;
using Framework.GameObjects;
using Framework.Rooms;
using Framework.Utilities;
using Godot;

namespace Framework.Objects.Animals;

[GameObject]
[Culler(CullAction.Destroy)]
public sealed partial class AnimalNode : AnimatedSprite2D, IPoolable
{
    private const int AppearZIndex = -70;
    private const int MoveZIndex = -10;
    private const float InitialVelocityY = -4f;
    private const float FlickyGravity = 0.09375f;
    private const int FlickyFrameDuration = 4;
    private const int CuckyFrameDuration = 2;

    private static readonly float[] BounceVelocityX = [3f, 2f, 2f, 1.5f, 1.75f, 2.5f, 1.25f];
    private static readonly float[] BounceVelocityY = [-4f, -4f, -3f, -3f, -3f, -3.5f, -1.5f];
    private float _bounceVelocityX;
    private float _bounceVelocityY;

    private float _gravity;
    private TileQuery? _tileQuery;
    private float _velocityX;
    private float _velocityY;

    [Export] private SpriteFrames _flickyFrames = null!;
    [Export] private SpriteFrames _pockyFrames = null!;
    [Export] private SpriteFrames _cuckyFrames = null!;
    [Export] private SpriteFrames _peckyFrames = null!;
    [Export] private SpriteFrames _pickyFrames = null!;
    [Export] private SpriteFrames _rickyFrames = null!;
    [Export] private SpriteFrames _rockyFrames = null!;

    public AnimalState State { get; set; }
    public int StateTimer { get; set; }

    [Export]
    public AnimalKind Kind
    {
        get;
        set => Animator.SetFrames(ResolveFrames(field = value));
    }

    public void ReCreate()
    {
        State = AnimalState.Appear;
        StateTimer = 0;
        _velocityX = 0f;
        _velocityY = InitialVelocityY;
    }

    public void EarlyUpdatePost()
    {
        Game game = Game.Current;

        if (State == AnimalState.Capsule)
        {
            UpdateCapsuleState(game);
            return;
        }

        float stepScale = game.StepScale;
        float nextVelocityY = _velocityY + _gravity * stepScale;

        Position = new Vector2(
            Position.X + _velocityX * stepScale,
            Position.Y + MathG.StepDeltaLagging(_velocityY, nextVelocityY, stepScale));
        _velocityY = nextVelocityY;

        if (State == AnimalState.Move && Animator.Timer == 0)
            Animator.RestoreFrame(1 + (_velocityY >= 0f ? 1 : 0));

        if (_velocityY < 0f) return;

        TileQuery? tileQuery = Room.Current.TileQuery ?? _tileQuery;
        if (tileQuery is null) return;

        HandleFloorLanding(tileQuery);
    }

    public void ResetForPool(int? zIndex = null) => ResetState(ResolveStageAnimalKind());

    public override void _Ready()
    {
        State = AnimalState.Appear;
        StateTimer = 0;
        _velocityX = 0f;
        _velocityY = InitialVelocityY;
        _bounceVelocityX = BounceVelocityX[(int)Kind];
        _bounceVelocityY = BounceVelocityY[(int)Kind];
        _gravity = Game.GlobalGravity;

        Animator.SetFrames(ResolveFrames(Kind));

        _tileQuery = Room.HasCurrent ? Room.Current.TileQuery : null;
    }

    public void ResetState(AnimalKind kind)
    {
        Kind = kind;
        State = AnimalState.Appear;
        StateTimer = 0;
        _velocityX = 0f;
        _velocityY = InitialVelocityY;
        _bounceVelocityX = BounceVelocityX[(int)kind];
        _bounceVelocityY = BounceVelocityY[(int)kind];
        _gravity = Game.GlobalGravity;
        Scale = new Vector2(-1f, 1f);
        ZAsRelative = true;
        ZIndex = AppearZIndex;

        Animator.SetFrames(ResolveFrames(kind));
        Animator.Clear(0);

        if (_tileQuery is null && Room.HasCurrent)
            _tileQuery = Room.Current.TileQuery;
    }

    private SpriteFrames ResolveFrames(AnimalKind kind) => kind switch
    {
        AnimalKind.Flicky => _flickyFrames,
        AnimalKind.Pocky => _pockyFrames,
        AnimalKind.Cucky => _cuckyFrames,
        AnimalKind.Pecky => _peckyFrames,
        AnimalKind.Picky => _pickyFrames,
        AnimalKind.Ricky => _rickyFrames,
        _ => _rockyFrames
    };

    private static AnimalKind ResolveStageAnimalKind()
    {
        if (!Game.HasCurrent) return AnimalKind.Flicky;

        AnimalKind[] animalSet = Game.Current.Stage.AnimalSet;
        return animalSet.Length > 0
            ? animalSet[GameRandom.Range(0, animalSet.Length - 1)]
            : AnimalKind.Flicky;
    }

    private void UpdateCapsuleState(Game game)
    {
        if (!game.AdvanceBaseStep || --StateTimer != 0) return;

        State = AnimalState.Appear;
        StateTimer = -1;
        ZIndex = MoveZIndex;
    }

    private void HandleFloorLanding(TileQuery tileQuery)
    {
        Rect2 bounds = GetBoundingBox();
        float floorDistance = tileQuery.CheckVertical(Position.X, bounds.End.Y - 1f, 1);
        if (floorDistance >= 0f) return;

        Position = new Vector2(Position.X, Position.Y + floorDistance);
        _velocityY = _bounceVelocityY;

        if (State == AnimalState.Appear)
            StartMoving();
    }

    private void StartMoving()
    {
        float scaleX = StateTimer < 0 ? GameRandom.Sign() : -1f;
        Scale = new Vector2(scaleX, Scale.Y);
        _velocityX = _bounceVelocityX * scaleX;
        State = AnimalState.Move;

        SpriteFrames frames = ResolveFrames(Kind);

        switch (Kind)
        {
            case AnimalKind.Flicky:
                _gravity = FlickyGravity;
                Animator.Start(frames, 1, 1, FlickyFrameDuration);
                break;

            case AnimalKind.Cucky:
                Animator.Start(frames, 1, 1, CuckyFrameDuration);
                break;
        }
    }
}
