using Framework.Animations;
using Framework.Audio;
using Framework.Camera;
using Framework.Core;
using Framework.Fade;
using Framework.GameObjects;
using Framework.Input;
using Framework.Network;
using Framework.Player;
using Framework.Player.Enums;
using Framework.Rooms;
using Framework.Utilities;
using Godot;

namespace Framework.Objects.Gui;

[GameObject(GameState.StopAll)]
public sealed partial class GuiPause : Node2D
{
    private const int OptionCount = 3;
    private const int HighlightCycleFrames = 16;
    private const int HighlightVisibleFrames = 8;
    private const float SelectionOffsetX = -3f;
    private const float SelectionOffsetY = -7f;
    private const float SelectionStepY = 16f;
    private const int ResumeOptionIndex = 0;
    private const int RestartOptionIndex = 1;

    private int _highlightTimer = -1;
    private float _lastCenterX = float.NaN;
    private float _lastCenterY = float.NaN;
    private int _lastOptionId = -1;
    private bool _lastSelectionVisible;
    private bool _skipFirstFrame = true;

    [Export] private Sprite2D _pauseIcon = null!;
    [Export] private Sprite2D _selectionIcon = null!;
    [Export] private SpriteFrames _pauseFrames = null!;
    [Export] private SpriteFrames _selectionFrames = null!;
    [Export] private AudioStream _bumperSound = null!;
    [Export] private AudioStream _beepSound = null!;
    [Export] private AudioStream _resumeSound = null!;
    [Export] private AudioStream _failSound = null!;

    public PauseState State { get; private set; }
    public int OptionId { get; private set; }

    public void EarlyUpdatePost()
    {
        Game game = Game.Current;

        if (_skipFirstFrame)
        {
            _skipFirstFrame = false;
            return;
        }

        if (State != PauseState.Navigation) return;

        if (game.AdvanceBaseStep)
            _highlightTimer = (_highlightTimer + 1) % HighlightCycleFrames;

        InputFrame input = ReadPauseInput(game);
        UpdateSelection(game, input);

        if (input.IsPressed(InputAction.Action1) || input.IsPressed(InputAction.Action2) ||
            input.IsPressed(InputAction.Action3) || input.IsPressed(InputAction.Start))
            ConfirmSelectedOption(game);
    }

    public override void _Ready()
    {
        Game game = Game.Current;
        game.SetState(GameState.StopAll);
        game.Audio?.PauseAll();

        State = PauseState.Navigation;
        _highlightTimer = -1;
        OptionId = 0;
        _skipFirstFrame = true;

        game.Audio?.PlaySfx(_bumperSound);

        _pauseIcon.Offset = OriginSpriteFrames.GetCenterOffset(_pauseFrames);
        _pauseIcon.Texture = _pauseFrames.GetFrameTexture(Animator.DefaultAnimationName, 0);

        _selectionIcon.Offset = OriginSpriteFrames.GetCenterOffset(_selectionFrames);
        _selectionIcon.Texture = _selectionFrames.GetFrameTexture(Animator.DefaultAnimationName, 0);
        _lastSelectionVisible = _selectionIcon.Visible;

        RefreshIcons();
    }

    public override void _ExitTree()
    {
        if (Game.HasCurrent && Game.Current.PauseMenu == this)
            Game.Current.PauseMenu = null;

        ExitTreeCore();
    }

    public override void _Process(double delta) => RefreshIcons();

    private static InputFrame ReadPauseInput(Game game)
    {
        if (!LanSession.IsActive) return game.Input.CheckMenu(0);

        InputFrame input = default;
        for (var p = 0; p < LanSession.MaxPlayers; p++)
        {
            if (!LanSession.IsSlotConnected(p)) continue;

            InputFrame slotInput = game.Input.CheckPressed(p);
            input = new InputFrame(input.Down | slotInput.Down, input.Press | slotInput.Press);
        }

        return input;
    }

    private void UpdateSelection(Game game, InputFrame input)
    {
        int previousOptionId = OptionId;

        if (input.IsPressed(InputAction.Down))
        {
            OptionId++;
            if (OptionId > OptionCount - 1)
                OptionId = 0;

            _highlightTimer = 0;
        }
        else if (input.IsPressed(InputAction.Up))
        {
            OptionId--;
            if (OptionId < 0)
                OptionId = OptionCount - 1;

            _highlightTimer = 0;
        }

        if (OptionId != previousOptionId) game.Audio?.PlaySfx(_beepSound);
    }

    private void ConfirmSelectedOption(Game game)
    {
        switch (OptionId)
        {
            case ResumeOptionIndex:
            {
                game.SetState(GameState.Normal);
                game.Audio?.ResumeAll();
                for (var p = 0; p < InputSystem.SlotCount; p++)
                    game.Input.ResetPressed(p);
                Destroy();

                game.Audio?.PlaySfx(_resumeSound);
                return;
            }
            case RestartOptionIndex:
            {
                PlayerNode? player = Room.Current.GetPlayer(0);
                if (player is { State: PlayerState.Death } || game.Session.LifeCount == 1)
                {
                    game.Audio?.PlaySfx(_failSound);
                    return;
                }

                State = PauseState.Restart;
                break;
            }
            default:
                State = PauseState.Exit;
                break;
        }

        game.AllowPause = false;
        game.Audio?.PlaySfx(_resumeSound);

        game.Fade.PerformBlack(FadeDirection.Out, 1, OnFadeHandleOption);
    }

    private void RefreshIcons()
    {
        View? view = Room.GetCurrentLocalView();
        if (view is null || !view.Visible) return;

        float centerX = MathF.Floor(view.FinalX + view.Width * 0.5f);
        float centerY = MathF.Floor(view.FinalY + view.Height * 0.5f);
        bool viewChanged = !centerX.IsExactlyEqual(_lastCenterX) || !centerY.IsExactlyEqual(_lastCenterY);
        bool optionChanged = OptionId != _lastOptionId;

        if (viewChanged)
        {
            _lastCenterX = centerX;
            _lastCenterY = centerY;
            _pauseIcon.Position = new Vector2(centerX, centerY);
        }

        bool selectionVisible = _highlightTimer < HighlightVisibleFrames;
        if (selectionVisible != _lastSelectionVisible)
        {
            _lastSelectionVisible = selectionVisible;
            _selectionIcon.Visible = selectionVisible;
        }

        if (viewChanged || optionChanged)
            _selectionIcon.Position = new Vector2(
                centerX + SelectionOffsetX,
                centerY + SelectionOffsetY + SelectionStepY * OptionId);

        if (!optionChanged) return;
        _lastOptionId = OptionId;

        int count = _selectionFrames.GetFrameCount(Animator.DefaultAnimationName);
        Texture2D? texture = count > 0
            ? _selectionFrames.GetFrameTexture(Animator.DefaultAnimationName, Math.Clamp(OptionId, 0, count - 1))
            : null;
        if (texture is not null && _selectionIcon.Texture != texture)
            _selectionIcon.Texture = texture;
    }

    private bool OnFadeHandleOption()
    {
        Game game = Game.Current;

        AudioSystem? audio = game.Audio;
        if (audio is not null && audio.IsSfxPlaying(_resumeSound)) return false;

        if (State == PauseState.Restart)
        {
            game.Session.LifeCount--;

            game.ClearLevelData();
            game.RestartRoom();
        }
        else
        {
            game.ClearLevelDataAll();
            game.GoToDevMenu();
        }

        return true;
    }
}
