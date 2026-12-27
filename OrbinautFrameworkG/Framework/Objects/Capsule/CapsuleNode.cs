using Framework.Animations;
using Framework.Culling;
using Framework.GameObjects;
using Framework.Objects.Animals;
using Framework.Objects.ExplosionDust;
using Framework.Objects.Gui;
using Framework.Objects.Solid;
using Framework.Player;
using Framework.Rooms;
using Framework.Utilities;
using Godot;

namespace Framework.Objects.Capsule;

[GameObject]
[Solid]
[Culler(CullAction.Reset)]
[AutoAnimate]
public sealed partial class CapsuleNode : AnimatedSprite2D
{
    private const int BreakWait = 29;
    private const int SpawnAnimalsWait = 180;
    private const int AnimalSpawnInterval = 8;
    private const int FirstAnimalCount = 8;
    private const int FirstAnimalTimerBase = 154;
    private const int FirstAnimalTimerStep = 8;
    private const int FirstAnimalXBase = -28;
    private const int FirstAnimalXStep = 7;
    private const int SecondAnimalTimer = 12;
    private const int SecondAnimalXMin = -25;
    private const int SecondAnimalXMax = 24;
    private const float ButtonOffsetY = -39f;
    private const float LockOffsetY = -23f;
    private const float GateOffsetY = -3f;
    private const float LockLaunchVelocityX = 8f;
    private const float LockLaunchVelocityY = -4f;
    private bool _detachDeferred;

    private GuiResults? _preCreatedResults;
    private int _waitTimer;

    [Export] private AudioStream _destroySound = null!;
    [Export] private CapsuleButton _capsuleButton = null!;
    [Export] private CapsuleGate _capsuleGate = null!;
    [Export] private CapsuleLock _capsuleLock = null!;
    [Export] private PackedScene _lockPrefab = null!;
    [Export] private PackedScene _gatePrefab = null!;
    [Export] private PackedScene _resultsPrefab = null!;

    public CapsuleState State { get; private set; }

    [Export] public bool SkipResults { get; set; }

    public void Destroy()
    {
        StageClearResultsHelper.DisposePreCreatedResults(ref _preCreatedResults);

        if (IsInstanceValid(_capsuleButton) && _capsuleButton.IsAlive)
            _capsuleButton.Destroy();

        if (IsInstanceValid(_capsuleLock) && _capsuleLock.IsAlive)
            _capsuleLock.Destroy();

        if (IsInstanceValid(_capsuleGate) && _capsuleGate.IsAlive)
            _capsuleGate.Destroy();

        DestroyCore();
    }

    public void OnRoomStart() => DetachEmbeddedParts();

    public void OnCulled()
    {
        if (IsInstanceValid(_capsuleButton) && _capsuleButton.IsAlive)
            _capsuleButton.DeactivateSelf();

        if (IsInstanceValid(_capsuleLock) && _capsuleLock.IsAlive)
            _capsuleLock.DeactivateSelf();

        if (IsInstanceValid(_capsuleGate) && _capsuleGate.IsAlive)
            _capsuleGate.DeactivateSelf();
    }

    public void ReCreate()
    {
        StageClearResultsHelper.DisposePreCreatedResults(ref _preCreatedResults);

        State = CapsuleState.Idle;
        _waitTimer = 0;

        StageClearResultsHelper.ApplyEndBound(Position.X);

        int effectiveZIndex = this.GetEffectiveZIndex();

        _capsuleButton.Reset();
        ConfigurePart(_capsuleButton, _capsuleButton.SpawnPosition, effectiveZIndex - 1);
        ResetLock(effectiveZIndex);
        ResetGate(effectiveZIndex);

        Animator.Clear(0);
    }

    public void EarlyUpdatePost()
    {
        Game game = Game.Current;

        foreach (PlayerNode player in Room.Current.Players)
            Solid.Resolve(player, SolidType.Full);

        switch (State)
        {
            case CapsuleState.Idle: UpdateIdle(game); break;
            case CapsuleState.Break: UpdateBreak(game); break;
            case CapsuleState.SpawnAnimals: UpdateSpawnAnimals(game); break;
            case CapsuleState.CheckResults: UpdateCheckResults(); break;
        }
    }

    public override void _Ready()
    {
        int effectiveZIndex = this.GetEffectiveZIndex();

        ConfigurePart(_capsuleButton, new Vector2(Position.X, Position.Y + ButtonOffsetY), effectiveZIndex - 1);
        ConfigurePart(_capsuleLock, new Vector2(Position.X, Position.Y + LockOffsetY), effectiveZIndex + 1);
        ConfigurePart(_capsuleGate, new Vector2(Position.X, Position.Y + GateOffsetY), effectiveZIndex + 1);

        StageClearResultsHelper.ApplyEndBound(Position.X);

        State = CapsuleState.Idle;
        _waitTimer = 0;

        Animator.Clear(0);
    }

    public override void _ExitTree()
    {
        StageClearResultsHelper.DisposePreCreatedResults(ref _preCreatedResults);

        ExitTreeCore();
    }

    private void ConfigurePart<T>(T part, Vector2 position, int zIndex) where T : Node2D, IGameObject
    {
        IGameObject gameObject = part;
        if (part.GetParent() == this)
        {
            Node? targetParent = GetParent();
            if (targetParent is not null && targetParent.IsNodeReady())
            {
                part.Reparent(targetParent, false);
                part.TopLevel = false;
            }
            else
            {
                part.TopLevel = true;
                if (!_detachDeferred)
                {
                    _detachDeferred = true;
                    CallDeferred(MethodName.DetachEmbeddedParts);
                }
            }
        }
        else
        {
            part.TopLevel = false;
        }

        gameObject.Position = position;
        gameObject.SpawnPosition = position;
        gameObject.ZAsRelative = false;
        gameObject.ZIndex = zIndex;
        gameObject.ActivateSelf();
    }

    private void DetachEmbeddedParts()
    {
        _detachDeferred = false;

        Node? targetParent = GetParent();
        if (targetParent is null || !targetParent.IsNodeReady()) return;

        DetachPart(_capsuleButton, targetParent);
        DetachPart(_capsuleLock, targetParent);
        DetachPart(_capsuleGate, targetParent);
    }

    private void DetachPart<T>(T? part, Node targetParent) where T : Node2D, IGameObject
    {
        if (part is null || !IsInstanceValid(part) || part.GetParent() != this) return;

        IGameObject gameObject = part;
        Vector2 position = gameObject.Position;
        Vector2 spawnPosition = gameObject.SpawnPosition;
        int zIndex = gameObject.ZIndex;
        bool wasActive = gameObject is { IsAlive: true, IsInactive: false };

        part.Reparent(targetParent, false);
        part.TopLevel = false;
        gameObject.Position = position;
        gameObject.SpawnPosition = spawnPosition;
        gameObject.ZAsRelative = false;
        gameObject.ZIndex = zIndex;

        if (wasActive)
            gameObject.ActivateSelf();
        else
            gameObject.DeactivateSelf();
    }

    private void ResetLock(int effectiveZIndex)
    {
        if (!IsInstanceValid(_capsuleLock) || !_capsuleLock.IsAlive)
        {
            _capsuleLock =
                Room.Current.SpawnObject<CapsuleLock>(_lockPrefab, Position.X, Position.Y + LockOffsetY,
                    effectiveZIndex + 1);
            _capsuleLock.TopLevel = false;
            _capsuleLock.ZAsRelative = false;
            _capsuleLock.ZIndex = effectiveZIndex + 1;
            return;
        }

        _capsuleLock.Launch(0f, 0f);
        ConfigurePart(_capsuleLock, _capsuleLock.SpawnPosition, effectiveZIndex + 1);
    }

    private void ResetGate(int effectiveZIndex)
    {
        if (!IsInstanceValid(_capsuleGate) || !_capsuleGate.IsAlive)
        {
            _capsuleGate =
                Room.Current.SpawnObject<CapsuleGate>(_gatePrefab, Position.X, Position.Y + GateOffsetY,
                    effectiveZIndex + 1);
            _capsuleGate.TopLevel = false;
            _capsuleGate.ZAsRelative = false;
            _capsuleGate.ZIndex = effectiveZIndex + 1;
            return;
        }

        ConfigurePart(_capsuleGate, _capsuleGate.SpawnPosition, effectiveZIndex + 1);

        if (_capsuleGate.SpriteFrames is not null)
            _capsuleGate.Animator.SetFrames(_capsuleGate.SpriteFrames);
        _capsuleGate.Animator.Clear(0);
    }

    private void UpdateIdle(Game game)
    {
        if (!_capsuleButton.IsPressed) return;

        _ = Room.Current.SpawnObject<ExplosionDustNode>(Position.X, _capsuleLock.Position.Y);

        game.Audio?.PlaySfx(_destroySound);

        ReadOnlySpan<PlayerNode> players = Room.Current.Players;
        for (var i = 0; i < players.Length; i++)
            ResetPlayerSuper(game, players[i], i);

        _capsuleLock.Launch(LockLaunchVelocityX, LockLaunchVelocityY);

        State = CapsuleState.Break;
        _waitTimer = BreakWait;

        game.Stage.GuiHud?.StopTimer();
    }

    private static void ResetPlayerSuper(Game game, PlayerNode other, int playerIndex)
    {
        if (playerIndex == 0 && other.SuperTimer > 0)
        {
            AudioStream? bgm = game.Stage.BgmTrack;
            if (bgm is not null)
                game.Audio?.PlayBgm(bgm);
        }

        other.SuperTimer = -1;
    }

    private void UpdateBreak(Game game)
    {
        if (!SkipResults && _preCreatedResults is null)
            _preCreatedResults = _resultsPrefab.Instantiate<GuiResults>();

        if (!game.AdvanceBaseStep || --_waitTimer >= 0) return;

        for (var i = 0; i < FirstAnimalCount; i++)
        {
            AnimalNode animal = Room.Current.SpawnObject<AnimalNode>(
                Position.X + FirstAnimalXBase + FirstAnimalXStep * i, Position.Y);

            animal.State = AnimalState.Capsule;
            animal.StateTimer = FirstAnimalTimerBase - FirstAnimalTimerStep * i;
        }

        State = CapsuleState.SpawnAnimals;
        _waitTimer = SpawnAnimalsWait;

        _capsuleGate.StartOpening();
    }

    private void UpdateSpawnAnimals(Game game)
    {
        if (!game.AdvanceBaseStep) return;

        if (game.FrameCounter % AnimalSpawnInterval == 0)
        {
            AnimalNode animal = Room.Current.SpawnObject<AnimalNode>(
                Position.X + GameRandom.Range(SecondAnimalXMin, SecondAnimalXMax), Position.Y);

            animal.State = AnimalState.Capsule;
            animal.StateTimer = SecondAnimalTimer;
        }
        else if (--_waitTimer == 0)
        {
            State = CapsuleState.CheckResults;
        }
    }

    private void UpdateCheckResults()
    {
        int count = Room.Current.ObjectCount;
        for (var i = 0; i < count; i++)
            if (Room.Current.GetObject(i) is AnimalNode animal && animal.IsDrawn())
                return;

        State = CapsuleState.Results;

        if (!SkipResults)
            StageClearResultsHelper.SpawnResults(Room.Current, _resultsPrefab, ref _preCreatedResults);
    }
}
