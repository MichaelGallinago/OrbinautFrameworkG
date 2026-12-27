using System.Globalization;
using Framework.Animations;
using Framework.Camera;
using Framework.Core;
using Framework.Fade;
using Framework.GameObjects;
using Framework.Localization;
using Framework.Player;
using Framework.Player.Enums;
using Framework.Rooms;
using Framework.Save;
using Godot;
using StageDirector = Framework.Rooms.StageDirectors.StageDirector;

namespace Framework.Objects.Gui;

[GameObject(GameState.StopObjects)]
public sealed partial class GuiResults : Node2D
{
    private const float OffsetLine1Start = -256f;
    private const float OffsetLine2Start = 256f;
    private const float OffsetRingsStart = 528f;
    private const float OffsetTimeStart = 512f;
    private const float OffsetTotalStart = 560f;
    private const float ReferenceViewWidth = 320f;
    private const float TimeRowOffsetY = 8f;
    private const float RingsRowOffsetY = 24f;
    private const float ScoreRowOffsetY = 56f;
    private const float KnucklesLine1Shift = 28f;
    private const float Line1OffsetY = -56f;
    private const float MultiActLine2Shift = 13f;
    private const float Line2OffsetY = -38f;
    private const float ActIconOffsetX = 98f;
    private const float ActIconOffsetY = 4f;
    private const float BonusIconOffsetX = -55f;
    private const float BonusLabelOffsetX = 97f;
    private const float BonusLabelOffsetY = -7f;
    private const float ContinueIconOffsetX = 112f;
    private const float ContinueIconOffsetY = 52f;
    private const int ContinueBlinkPeriod = 32;
    private const int ContinueBlinkOffset = 2;
    private const int ContinueBlinkVisibleThreshold = 16;
    private const int ContinueFrameCount = 2;
    private const int RingBonusMultiplier = 100;
    private const int MoveOutSpeedMultiplier = -2;

    private PlayerCharacter? _cachedLine1Character;
    private float _cachedLine1Width;
    private int _cachedLine2SingleAct = -1;
    private float _cachedLine2Width;
    private int _cachedRingBonus = int.MinValue;
    private float _cachedRingsWidth;
    private float _cachedScoreWidth;
    private int _cachedTimeBonus = int.MinValue;
    private float _cachedTimeWidth;
    private int _cachedTotalBonus = int.MinValue;

    private int _continueTimer;
    private int _lastActIndex = -1;
    private PlayerCharacter? _lastContinueCharacter;
    private int _lastContinueFrame = -1;

    private float _offsetLine1 = OffsetLine1Start;
    private float _offsetLine2 = OffsetLine2Start;
    private float _offsetRings = OffsetRingsStart;
    private float _offsetTime = OffsetTimeStart;
    private float _offsetTotal = OffsetTotalStart;

    private PlayerNode? _player;
    private int _ringBonus;
    private float _speedX = GuiResultsTally.SpeedX;
    private ResultsState _state;
    private int _stateTimer;
    private int _timeBonus;
    private int _totalBonus;

    [Export] private Label _line1 = null!;
    [Export] private Label _line2 = null!;
    [Export] private Sprite2D _actIcon = null!;
    [Export] private Sprite2D _timeIcon = null!;
    [Export] private Label _timeText = null!;
    [Export] private Sprite2D _ringsIcon = null!;
    [Export] private Label _ringsText = null!;
    [Export] private Sprite2D _scoreIcon = null!;
    [Export] private Label _scoreText = null!;
    [Export] private Sprite2D _continueIcon = null!;
    [Export] private SpriteFrames _actFrames = null!;
    [Export] private SpriteFrames _timeFrames = null!;
    [Export] private SpriteFrames _ringsFrames = null!;
    [Export] private SpriteFrames _scoreFrames = null!;
    [Export] private SpriteFrames _continueSonicFrames = null!;
    [Export] private SpriteFrames _continueTailsFrames = null!;
    [Export] private SpriteFrames _continueKnucklesFrames = null!;
    [Export] private SpriteFrames _continueAmyFrames = null!;
    [Export] private AudioStream _actClearBgm = null!;
    [Export] private AudioStream _beepSound = null!;
    [Export] private AudioStream _tallySound = null!;
    [Export] private AudioStream _continueSound = null!;
    [Export] private Font _largeFont = null!;
    [Export] private Font _digitsFont = null!;

    public void EarlyUpdatePost()
    {
        Game game = Game.Current;

        if (_state == ResultsState.Tally && (_timeBonus > 0 || _ringBonus > 0) && GuiResultsTally.IsSkipPressed(game))
            GuiResultsTally.FastForward(ref _timeBonus, ref _ringBonus, ref _totalBonus, game);

        if (!game.AdvanceBaseStep) return;

        switch (_state)
        {
            case ResultsState.Load:
                if (--_stateTimer > 0)
                    break;

                _stateTimer = GuiResultsTally.MoveTimer;
                _state = ResultsState.MoveIn;
                UpdateMoveState();
                break;

            case ResultsState.MoveIn:
            case ResultsState.MoveOut:
                UpdateMoveState();
                break;

            case ResultsState.Tally:
                UpdateTallyState(game);
                break;

            case ResultsState.PostTally:
                UpdatePostTallyState(game);
                break;
        }
    }

    public override void _Ready()
    {
        Game game = Game.Current;
        game.Stage.BgmTrack = null;
        game.AllowPause = false;

        Visible = false;

        _continueTimer = -1;
        _state = ResultsState.Load;
        _stateTimer = GuiResultsTally.LoadTimer;
        _totalBonus = 0;
        _ringBonus = game.Session.PlayerRings * RingBonusMultiplier;
        _player = Room.Current.GetPlayer(0);

        game.Audio?.PlayBgm(_actClearBgm);

        int stageTime = game.Stage.GuiHud?.LocalTimer ?? 0;
        _timeBonus = GuiResultsTally.CalculateTimeBonus(stageTime);

        ConfigureVisuals();
    }

    public override void _Process(double delta)
    {
        if (_state == ResultsState.Load) return;

        Visible = true;

        Game game = Game.Current;

        View? view = Room.GetCurrentLocalView();
        if (view is null || !view.Visible) return;

        float centerX = MathF.Floor(view.FinalX + view.Width * 0.5f);
        float centerY = MathF.Floor(view.FinalY + view.Height * 0.5f);
        float factorX = view.Width / ReferenceViewWidth;
        bool isSingleAct = game.Stage.ActIndex == Game.ActSingle;

        UpdateHeaderLines(game, centerX, centerY, factorX, isSingleAct);

        UpdateBonusRow(_timeIcon, _timeText, _timeBonus, ref _cachedTimeBonus, ref _cachedTimeWidth,
            centerX + _offsetTime * factorX, centerY + TimeRowOffsetY);
        UpdateBonusRow(_ringsIcon, _ringsText, _ringBonus, ref _cachedRingBonus, ref _cachedRingsWidth,
            centerX + _offsetRings * factorX, centerY + RingsRowOffsetY);
        UpdateBonusRow(_scoreIcon, _scoreText, _totalBonus, ref _cachedTotalBonus, ref _cachedScoreWidth,
            centerX + _offsetTotal * factorX, centerY + ScoreRowOffsetY);

        RefreshContinueIcon(game, centerX, centerY);
    }

    private void ConfigureVisuals()
    {
        GuiResultsLayout.ConfigureLineLabel(_line1, _largeFont);
        GuiResultsLayout.ConfigureLineLabel(_line2, _largeFont);

        GuiResultsLayout.ConfigureIcon(_actIcon, _actFrames);
        _actIcon.Visible = false;

        GuiResultsLayout.ConfigureIcon(_timeIcon, _timeFrames);
        GuiResultsLayout.ConfigureText(_timeText, _digitsFont);
        GuiResultsLayout.ConfigureIcon(_ringsIcon, _ringsFrames);
        GuiResultsLayout.ConfigureText(_ringsText, _digitsFont);
        GuiResultsLayout.ConfigureIcon(_scoreIcon, _scoreFrames);
        GuiResultsLayout.ConfigureText(_scoreText, _digitsFont);

        _continueIcon.Visible = false;
    }

    private void UpdateMoveState()
    {
        UpdateOffsets();

        if (_state == ResultsState.MoveIn)
        {
            if (--_stateTimer == 0)
                _state = ResultsState.Tally;
        }
        else if (_offsetTotal >= OffsetTotalStart)
        {
            if (TryLoadNextRoom(true))
                _state = ResultsState.Exit;
        }
    }

    private void UpdateTallyState(Game game)
    {
        if (_timeBonus > 0 || _ringBonus > 0)
        {
            GuiResultsTally.StepTally(ref _timeBonus, ref _ringBonus, ref _totalBonus, game, _beepSound);
            return;
        }

        _state = ResultsState.PostTally;

        if (_totalBonus >= GuiResultsTally.TotalBonusContinueThreshold)
        {
            _continueTimer = 0;
            _stateTimer = GuiResultsTally.PostTallyTimerTotal;
            game.Session.ContinueCount++;
        }
        else
        {
            _stateTimer = GuiResultsTally.PostTallyTimerOther;
        }

        game.Audio?.PlaySfx(_tallySound);
    }

    private void UpdatePostTallyState(Game game)
    {
        if (_continueTimer >= 0 && ++_continueTimer == GuiResultsTally.ContinueTimerStart)
            game.Audio?.PlaySfx(_continueSound);

        if (--_stateTimer != 0)
            return;

        if (game.Stage.ProgressFlag > 0)
        {
            if (game.Session.GameProgressFlag < SaveData.GameProgressMax)
                game.Session.GameProgressFlag = game.Stage.ProgressFlag;

            game.SaveData(game.Session.CurrentSaveSlot);
        }

        if (Room.Current.IsTransitioning)
        {
            _state = ResultsState.MoveOut;
            _speedX *= MoveOutSpeedMultiplier;
        }
        else
        {
            _state = ResultsState.Exit;
            game.Fade.PerformBlack(FadeDirection.Out, 1, OnFadeLoadNextRoom);
        }
    }

    private void UpdateOffsets()
    {
        _offsetLine1 = MathF.Min(_offsetLine1 + _speedX, 0f);
        _offsetLine2 = MathF.Max(_offsetLine2 - _speedX, 0f);
        _offsetTime = MathF.Max(_offsetTime - _speedX, 0f);
        _offsetRings = MathF.Max(_offsetRings - _speedX, 0f);
        _offsetTotal = MathF.Max(_offsetTotal - _speedX, 0f);
    }

    private void UpdateHeaderLines(Game game, float centerX, float centerY, float factorX, bool isSingleAct)
    {
        PlayerCharacter playerCharacter = _player?.PlayerType ?? game.Session.PlayerMain;
        float line1Shift = !isSingleAct && playerCharacter == PlayerCharacter.Knuckles ? KnucklesLine1Shift : 0f;

        if (playerCharacter != _cachedLine1Character)
        {
            _cachedLine1Character = playerCharacter;
            string line1Text = GuiResultsLayout.GetCharacterText(playerCharacter) + " " + Loc.GuiResults.Got;
            _cachedLine1Width = _largeFont.GetStringSize(line1Text, fontSize: GuiResultsLayout.LargeFontSize).X;
            _line1.Text = line1Text;
            _line1.HorizontalAlignment = HorizontalAlignment.Left;
        }

        _line1.Position = new Vector2(
            MathF.Floor(centerX + _offsetLine1 * factorX - line1Shift - _cachedLine1Width * 0.5f),
            centerY + Line1OffsetY);

        int singleActKey = isSingleAct ? 1 : 0;
        if (singleActKey != _cachedLine2SingleAct)
        {
            _cachedLine2SingleAct = singleActKey;
            string line2Text = isSingleAct ? Loc.GuiResults.ThroughZone : Loc.GuiResults.ThroughAct;
            _cachedLine2Width = _largeFont.GetStringSize(line2Text, fontSize: GuiResultsLayout.LargeFontSize).X;
            _line2.Text = line2Text;
            _line2.HorizontalAlignment = HorizontalAlignment.Left;
        }

        float line2Center = centerX + _offsetLine2 * factorX - (isSingleAct ? 0f : MultiActLine2Shift);
        _line2.Position = new Vector2(MathF.Floor(line2Center - _cachedLine2Width * 0.5f), centerY + Line2OffsetY);

        if (isSingleAct)
        {
            _actIcon.Visible = false;
            return;
        }

        _actIcon.Visible = true;
        if (_lastActIndex != game.Stage.ActIndex)
        {
            _lastActIndex = game.Stage.ActIndex;
            GuiResultsLayout.SetIconFrame(_actIcon, _actFrames, game.Stage.ActIndex);
        }

        GuiResultsLayout.PositionIcon(_actIcon, centerX + _offsetLine2 * factorX + ActIconOffsetX,
            centerY + Line2OffsetY + ActIconOffsetY);
    }

    private static void UpdateBonusRow(
        Sprite2D icon,
        Label label,
        int value,
        ref int cachedValue,
        ref float cachedWidth,
        float baseX,
        float y)
    {
        GuiResultsLayout.PositionIcon(icon, baseX + BonusIconOffsetX, y);
        if (value != cachedValue)
        {
            cachedValue = value;
            label.Text = value.ToString(CultureInfo.InvariantCulture);
            label.HorizontalAlignment = HorizontalAlignment.Left;
            cachedWidth = label.GetMinimumSize().X;
        }

        label.Position = new Vector2(MathF.Floor(baseX + BonusLabelOffsetX - cachedWidth), y + BonusLabelOffsetY);
    }

    private void RefreshContinueIcon(Game game, float centerX, float centerY)
    {
        if (_continueTimer <= GuiResultsTally.ContinueTimerStart)
        {
            _continueIcon.Visible = false;
            return;
        }

        int timer = (_continueTimer - ContinueBlinkOffset) % ContinueBlinkPeriod;
        if (timer < ContinueBlinkVisibleThreshold)
        {
            _continueIcon.Visible = false;
            return;
        }

        int viewIndex = Room.GetCurrentLocalView()?.Index ?? 0;
        PlayerCharacter character = viewIndex > 0
            ? game.Session.PlayerCpu
            : game.Session.PlayerMain;

        int frame = (int)(_continueTimer / (float)GuiResultsTally.ContinueTimerPlay) % ContinueFrameCount;
        if (character != _lastContinueCharacter || frame != _lastContinueFrame)
        {
            _lastContinueCharacter = character;
            _lastContinueFrame = frame;

            SpriteFrames frames = ResolveContinueFrames(character);
            int count = frames.GetFrameCount(Animator.DefaultAnimationName);
            if (count > 0)
            {
                Texture2D? texture =
                    frames.GetFrameTexture(Animator.DefaultAnimationName, Math.Clamp(frame, 0, count - 1));
                if (texture is not null && _continueIcon.Texture != texture)
                    _continueIcon.Texture = texture;
            }
        }

        _continueIcon.Position = new Vector2(centerX + ContinueIconOffsetX, centerY + ContinueIconOffsetY);
        _continueIcon.Visible = true;
    }

    private SpriteFrames ResolveContinueFrames(PlayerCharacter character) => character switch
    {
        PlayerCharacter.Tails => _continueTailsFrames,
        PlayerCharacter.Knuckles => _continueKnucklesFrames,
        PlayerCharacter.Amy => _continueAmyFrames,
        _ => _continueSonicFrames
    };

    private bool OnFadeLoadNextRoom() => TryLoadNextRoom(false);

    private static bool TryLoadNextRoom(bool saveTransition)
    {
        Game game = Game.Current;

        if (game.IsBgmPlaying()) return false;

        if (saveTransition && Room.HasCurrent)
            Room.Current.TransitionSave?.SaveData();

        string? nextStage = game.Stage.NextStageScene ?? StageDirector.Current?.NextStageScene;
        game.ClearLevelDataAll(!saveTransition);

        if (nextStage is null)
            game.RestartRoom();
        else
            game.ChangeScene(nextStage);

        return true;
    }
}
