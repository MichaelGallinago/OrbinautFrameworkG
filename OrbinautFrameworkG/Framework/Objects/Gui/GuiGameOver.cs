using Framework.Animations;
using Framework.Camera;
using Framework.Core;
using Framework.Fade;
using Framework.GameObjects;
using Framework.Input;
using Framework.Rooms;
using Framework.Utilities;
using Godot;

namespace Framework.Objects.Gui;

[GameObject(GameState.StopObjects)]
public sealed partial class GuiGameOver : Node2D
{
    private const int InitialWaitTimer = 720;
    private const int InitialOffsetX = 208;
    private const int SpeedX = 16;
    private const int ContinueFrameCounter = 36000;
    private const int DefaultStartingLives = 3;
    private const float ReferenceViewWidth = 320f;

    private float _lastCenterX = float.NaN;
    private float _lastCenterY = float.NaN;
    private float _lastFactorX = float.NaN;
    private float _lastOffsetX = float.NaN;

    private int _waitTimer = InitialWaitTimer;

    [Export(PropertyHint.File, "*.tscn")] private string _continueRoomScene = string.Empty;
    [Export] private SpriteFrames _leftFrames = null!;
    [Export] private SpriteFrames _rightFrames = null!;
    [Export] private AudioStream _gameOverBgm = null!;

    public GameoverState State { get; private set; }
    public float OffsetX { get; private set; }
    public int ImageIndex { get; private set; }

    /// <summary>
    ///     Left half of the game over banner.
    /// </summary>
    [Export]
    public Sprite2D LeftIcon { get; private set; } = null!;

    /// <summary>
    ///     Right half of the game over banner.
    /// </summary>
    [Export]
    public Sprite2D RightIcon { get; private set; } = null!;

    public void EarlyUpdatePost()
    {
        Game game = Game.Current;

        switch (State)
        {
            case GameoverState.SlideIn:
            {
                if (!game.AdvanceBaseStep) break;

                OffsetX = MathF.Max(OffsetX - SpeedX, 0);
                if (OffsetX == 0)
                    State = GameoverState.Wait;
                break;
            }

            case GameoverState.Wait: UpdateWaitState(game); break;
        }

        RefreshIcons();
    }

    public override void _Ready()
    {
        Game game = Game.Current;
        game.AllowPause = false;

        ImageIndex = game.Session.LifeCount > 0 && game.FrameCounter >= ContinueFrameCounter ? 1 : 0;
        State = GameoverState.SlideIn;
        OffsetX = InitialOffsetX;

        game.Audio?.PlayBgm(_gameOverBgm);

        LeftIcon.Offset = OriginSpriteFrames.GetCenterOffset(_leftFrames);
        LeftIcon.Texture = _leftFrames.GetFrameTexture(Animator.DefaultAnimationName, ImageIndex);

        RightIcon.Offset = OriginSpriteFrames.GetCenterOffset(_rightFrames);
        RightIcon.Texture = _rightFrames.GetFrameTexture(Animator.DefaultAnimationName, 0);

        RefreshIcons();
    }

    public override void _Process(double delta) => RefreshIcons();

    private void UpdateWaitState(Game game)
    {
        InputFrame input = game.Input.CheckPressed(0);
        if (input.IsPressed(InputAction.Action1) || input.IsPressed(InputAction.Action2) ||
            input.IsPressed(InputAction.Action3) || _waitTimer == 0)
        {
            State = GameoverState.Exit;
            game.Audio?.StopBgm(1f);
            game.Fade.PerformBlack(FadeDirection.Out, 1, OnFadeContinueGame);
        }
        else if (game.AdvanceBaseStep)
        {
            _waitTimer--;
        }
    }

    private void RefreshIcons()
    {
        View? view = Room.GetCurrentLocalView();
        if (view is null || !view.Visible) return;

        float centerX = MathF.Floor(view.FinalX + view.Width * 0.5f);
        float centerY = MathF.Floor(view.FinalY + view.Height * 0.5f);
        float factorX = view.Width / ReferenceViewWidth;

        if (centerX.IsExactlyEqual(_lastCenterX) && centerY.IsExactlyEqual(_lastCenterY) &&
            factorX.IsExactlyEqual(_lastFactorX) && OffsetX.IsExactlyEqual(_lastOffsetX)) return;

        _lastCenterX = centerX;
        _lastCenterY = centerY;
        _lastFactorX = factorX;
        _lastOffsetX = OffsetX;

        LeftIcon.Position = new Vector2(centerX - OffsetX * factorX, centerY);
        RightIcon.Position = new Vector2(centerX + OffsetX * factorX, centerY);
    }

    private bool OnFadeContinueGame()
    {
        Game game = Game.Current;

        if (game.IsBgmPlaying()) return false;

        if (ImageIndex == 1)
            HandleTimeOver(game);
        else
            HandleGameOver(game);

        return true;
    }

    private static void HandleTimeOver(Game game)
    {
        CheckpointData? checkpoint = game.Session.Checkpoint;
        if (checkpoint is not null)
            game.Session.Checkpoint = checkpoint.Value with { FrameCounter = 0 };

        game.ClearLevelData();
        game.RestartRoom();
    }

    private void HandleGameOver(Game game)
    {
        game.Session.LifeCount = DefaultStartingLives;
        game.Session.ScoreCount = 0;

        game.ClearLevelDataAll();
        game.SaveData(game.Session.CurrentSaveSlot);

        game.ChangeScene(game.Session.ContinueCount > 0 && !string.IsNullOrEmpty(_continueRoomScene)
            ? _continueRoomScene
            : game.Catalog.StartRoomScene);
    }
}
