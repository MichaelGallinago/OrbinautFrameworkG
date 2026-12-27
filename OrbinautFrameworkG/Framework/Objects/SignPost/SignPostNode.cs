using Framework.Camera;
using Framework.Culling;
using Framework.GameObjects;
using Framework.Input;
using Framework.Objects.Gui;
using Framework.Objects.Sparkle;
using Framework.Player;
using Framework.Player.Enums;
using Framework.Rooms;
using Godot;

namespace Framework.Objects.SignPost;

[GameObject]
[Culler(CullAction.Pause)]
public sealed partial class SignPostNode : AnimatedSprite2D
{
    private const int SpinTimer = 60;
    private const int SparkleTimer = 12;
    private const int SparkleCount = 8;
    private const int TriggerMaxDistance = 24;
    private const int EndBoundOffset = -24;
    private const int SpinFrameDuration = 2;

    private static readonly sbyte[] SparkleX = [-24, 8, -16, 24, 0, 16, -24, 24];
    private static readonly sbyte[] SparkleY = [-16, 8, 0, -8, -8, 0, 8, 16];

    private PlayerNode? _player;
    private GuiResults? _precreatedResults;
    private int _sparkleIndex;
    private int _sparkleTimer;
    private int _spinCycle;
    private int _spinTimer;

    [Export] private SpriteFrames _sonicFrames = null!;
    [Export] private SpriteFrames _tailsFrames = null!;
    [Export] private SpriteFrames _knucklesFrames = null!;
    [Export] private SpriteFrames _amyFrames = null!;
    [Export] private PackedScene _resultsPrefab = null!;
    [Export] private AudioStream _sound = null!;

    [Export] public SpriteFrames BaseFrames { get; private set; } = null!;
    [Export] public SignPostState State { get; private set; }

    public void ReCreate()
    {
        ReCreateCore();
        ResetState();
        StageClearResultsHelper.ApplyEndBound(Position.X);
        Animator.SetFrames(BaseFrames);
        Animator.Clear(0);
    }

    public void EarlyUpdatePost()
    {
        Game game = Game.Current;

        switch (State)
        {
            case SignPostState.Idle: UpdateIdle(game); break;
            case SignPostState.Rotate: UpdateRotate(game); break;
            case SignPostState.CheckResults:
            case SignPostState.Results: UpdateResults(); break;
        }
    }

    public override void _Ready()
    {
        StageClearResultsHelper.ApplyEndBound(Position.X);
        ResetState();

        Animator.SetFrames(BaseFrames);
        Animator.Clear(0);
    }

    public override void _ExitTree()
    {
        StageClearResultsHelper.DisposePreCreatedResults(ref _precreatedResults);
        ExitTreeCore();
    }

    private void ResetState()
    {
        State = SignPostState.Idle;
        _spinTimer = 0;
        _spinCycle = 0;
        _player = null;
        _sparkleTimer = 0;
        _sparkleIndex = 0;
    }

    private void UpdateIdle(Game game)
    {
        PlayerNode? player = Room.Current.GetPlayer(0);
        if (player is null) return;

        var playerX = (int)MathF.Floor(player.Position.X);
        float rawLeft = Position.X;
        float rawRight = Position.X + TriggerMaxDistance * Scale.X;
        var left = (int)MathF.Floor(MathF.Min(rawLeft, rawRight));
        var right = (int)MathF.Floor(MathF.Max(rawLeft, rawRight));
        if (playerX < left || playerX >= right) return;

        if (player.SuperTimer > 0)
        {
            AudioStream? bgm = game.Stage.BgmTrack;
            if (bgm is not null)
                game.Audio?.PlayBgm(bgm);
        }

        foreach (PlayerNode other in Room.Current.Players)
            other.SuperTimer = -1;

        game.Stage.GuiHud?.StopTimer();

        State = SignPostState.Rotate;
        _player = player;

        game.Audio?.PlaySfx(_sound);
    }

    private void UpdateRotate(Game game)
    {
        if (!game.AdvanceBaseStep) return;

        if (--_spinTimer < 0)
            AdvanceSpinCycle();

        UpdateSparkles();
    }

    private void AdvanceSpinCycle()
    {
        _spinTimer = SpinTimer;

        switch (++_spinCycle)
        {
            case 1:
                _precreatedResults ??= _resultsPrefab.Instantiate<GuiResults>();
                if (Animator.Timer == 0)
                    Animator.Start(BaseFrames, 1, 0, SpinFrameDuration);
                break;

            case 2:
                if (Animator.Frames == BaseFrames)
                    Animator.Start(GetCharacterFrames(), 0, 0, SpinFrameDuration);
                break;

            case 3:
                State = SignPostState.CheckResults;
                Animator.Clear(0);
                break;
        }
    }

    private void UpdateSparkles()
    {
        if (--_sparkleTimer >= 0) return;

        _ = Room.Current.SpawnObject<SparkleNode>(
            Position.X + SparkleX[_sparkleIndex], Position.Y + SparkleY[_sparkleIndex]);

        if (++_sparkleIndex > SparkleCount - 1)
            _sparkleIndex = 0;

        _sparkleTimer = SparkleTimer;
    }

    private void UpdateResults()
    {
        Room room = Room.Current;
        bool isTransition = room.IsTransitioning;

        if (!isTransition)
            LockPlayersForActClear(room);
        else
            ApplyTransitionVictoryPoses(room);

        if (State == SignPostState.CheckResults)
            TrySpawnResults(room, isTransition);
    }

    private static void LockPlayersForActClear(Room room)
    {
        foreach (PlayerNode other in room.Players)
            LockPlayerForActClear(other);
    }

    private static void LockPlayerForActClear(PlayerNode other)
    {
        if (other.IsControlDisabled) return;

        other.CpuControlTimer = 0;

        if (other.InputLockControl) return;

        other.InputDown = default;
        other.InputPress = default;

        ViewData? data = other.ViewDataReference;
        if (data is not null && data.Index == other.PlayerIndex)
            other.InputDown = InputFrame.WithDown(other.InputDown, InputFrame.GetBit(InputAction.Right));

        other.InputLockControl = true;
    }

    private void ApplyTransitionVictoryPoses(Room room)
    {
        SignPostState resultsState = State;
        PlayerNode? leadPlayer = _player;

        foreach (PlayerNode other in room.Players)
            ApplyTransitionVictoryPose(other, resultsState, leadPlayer);
    }

    private static void ApplyTransitionVictoryPose(
        PlayerNode other,
        SignPostState resultsState,
        PlayerNode? leadPlayer)
    {
        if (!other.IsGrounded || other.IsControlDisabled) return;

        if (resultsState == SignPostState.CheckResults ||
            (leadPlayer is not null && leadPlayer.Animation == PlayerAnimation.ActClear))
            other.SetVictoryPose();
    }

    private void TrySpawnResults(Room room, bool isTransition)
    {
        PlayerNode? player = _player;

        if (!isTransition)
        {
            if (player is null || player.Position.X < room.EndBound + EndBoundOffset) return;
        }
        else if (player is null || !player.IsGrounded)
        {
            return;
        }

        StageClearResultsHelper.SpawnResults(room, _resultsPrefab, ref _precreatedResults);

        State = SignPostState.Results;
    }

    private SpriteFrames GetCharacterFrames()
    {
        PlayerNode? player = _player;
        return player?.PlayerType switch
        {
            PlayerCharacter.Tails => _tailsFrames,
            PlayerCharacter.Knuckles => _knucklesFrames,
            PlayerCharacter.Amy => _amyFrames,
            _ => _sonicFrames
        };
    }
}
