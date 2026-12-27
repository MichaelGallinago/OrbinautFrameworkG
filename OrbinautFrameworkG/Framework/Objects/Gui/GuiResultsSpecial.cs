using System.Globalization;
using Framework.Camera;
using Framework.Core;
using Framework.Fade;
using Framework.GameObjects;
using Framework.Localization;
using Framework.Player.Enums;
using Framework.Rooms;
using Framework.Utilities;
using Godot;

namespace Framework.Objects.Gui;

[GameObject(GameState.StopAll)]
public sealed partial class GuiResultsSpecial : Node2D
{
    private const int OffsetLine1Start = -288;
    private const int OffsetLine2Start = 288;
    private const int OffsetScoreStart = 528;
    private const int OffsetRingsStart = 544;
    private const int SpeedX = 16;
    private const int LoadTimer = 20;
    private const int MoveTimer = 180;
    private const int WaitExitTimer = 120;
    private const int SuperMessageTimer = 180;
    private const int RingBonusInitial = 50;
    private const int TitleFontSize = 16;
    private const int DigitsFontSize = 11;
    private const int RingScoreMultiplier = 100;
    private const int BeepIntervalFrames = 4;
    private const int AllEmeraldsCount = 7;
    private const float MoveOutSpeedMultiplier = 2f;
    private const float ReferenceViewWidth = 320f;
    private const float Line1OffsetY = -88f;
    private const float Line2OffsetY = -70f;
    private const float ScoreRowOffsetY = 32f;
    private const float RingsRowOffsetY = 56f;
    private const float ValueLabelOffsetX = 97f;
    private const float ValueLabelOffsetY = -7f;
    private const float RowIconOffsetX = -75f;
    private const float EmeraldsOffsetY = -36f;

    private static readonly Vector2[] EmeraldOffsets =
    [
        new(0f, 0f),
        new(24f, 12f),
        new(24f, 36f),
        new(0f, 48f),
        new(-24f, 36f),
        new(-24f, 12f),
        new(0f, 24f)
    ];

    private float _cachedLine1Width;
    private float _cachedLine2Width;
    private float _cachedRingsWidth;
    private float _cachedScoreWidth;

    private bool _hidden;
    private int _lastEmeraldCount = -1;
    private bool _lastMessageEmerald;
    private bool _lastMessageSuper;
    private PlayerCharacter? _lastPlayerCharacter;
    private int _lastRingBonus = int.MinValue;
    private int _lastTotalScore = int.MinValue;

    private bool _messageSuper;

    private float _offsetLine1 = OffsetLine1Start;
    private float _offsetLine2 = OffsetLine2Start;
    private float _offsetRings = OffsetRingsStart;
    private float _offsetScore = OffsetScoreStart;
    private int _ringBonus;
    private SpecialResultsState _state;
    private int _stateTimer;
    private int _totalScore;

    [Export] private Label _line1 = null!;
    [Export] private Label _line2 = null!;
    [Export] private Sprite2D _scoreIcon = null!;
    [Export] private Label _scoreText = null!;
    [Export] private Sprite2D _ringsIcon = null!;
    [Export] private Label _ringsText = null!;
    [Export] private Sprite2D[] _emeralds = [];
    [Export] private SpriteFrames _scoreFrames = null!;
    [Export] private SpriteFrames _ringsFrames = null!;
    [Export] private SpriteFrames _emeraldFrames = null!;
    [Export] private AudioStream _actClearBgm = null!;
    [Export] private AudioStream _warpEnterSound = null!;
    [Export] private AudioStream _beepSound = null!;
    [Export] private AudioStream _tallySound = null!;
    [Export] private AudioStream _allEmeraldsBgm = null!;
    [Export] private Font _largeAlternateFont = null!;
    [Export] private Font _digitsAlternateFont = null!;

    public bool MessageEmerald { get; set; }

    public void EarlyUpdatePost()
    {
        Game game = Game.Current;

        if (_state == SpecialResultsState.Tally && _ringBonus > 0 && GuiResultsTally.IsSkipPressed(game))
            FastForwardTally(game);

        if (!game.AdvanceBaseStep) return;

        switch (_state)
        {
            case SpecialResultsState.Load:
                if (--_stateTimer > 0)
                    break;

                _stateTimer = MoveTimer;
                _state = SpecialResultsState.Move;
                UpdateMoveOrWaitExit(game);
                break;

            case SpecialResultsState.Move:
            case SpecialResultsState.WaitExit:
                UpdateMoveOrWaitExit(game);
                break;

            case SpecialResultsState.Tally:
                UpdateTally(game);
                break;

            case SpecialResultsState.SuperMessage:
                UpdateSuperMessage(game);
                break;
        }
    }

    public override void _Ready()
    {
        Visible = false;

        Game game = Game.Current;
        game.AllowPause = false;

        _state = SpecialResultsState.Load;
        _stateTimer = LoadTimer;
        _ringBonus = RingBonusInitial;
        _totalScore = 0;
        _messageSuper = false;

        game.Audio?.PlayBgm(_actClearBgm);

        GuiResultsLayout.ConfigureLabel(_line1, _largeAlternateFont, TitleFontSize);
        GuiResultsLayout.ConfigureLabel(_line2, _largeAlternateFont, TitleFontSize);
        GuiResultsLayout.ConfigureIcon(_scoreIcon, _scoreFrames);
        GuiResultsLayout.ConfigureLabel(_scoreText, _digitsAlternateFont, DigitsFontSize);
        GuiResultsLayout.ConfigureIcon(_ringsIcon, _ringsFrames);
        GuiResultsLayout.ConfigureLabel(_ringsText, _digitsAlternateFont, DigitsFontSize);

        int emeraldCount = Math.Min(_emeralds.Length, EmeraldOffsets.Length);
        for (var i = 0; i < emeraldCount; i++)
            GuiResultsLayout.ConfigureIcon(_emeralds[i], _emeraldFrames, i);
    }

    public override void _Process(double delta)
    {
        if (_hidden)
        {
            Visible = false;
            return;
        }

        if (_state == SpecialResultsState.Load) return;

        Visible = true;

        Game game = Game.Current;

        View? view = Room.GetCurrentLocalView();
        if (view is null || !view.Visible) return;

        float centerX = MathF.Floor(view.FinalX + view.Width * 0.5f);
        float centerY = MathF.Floor(view.FinalY + view.Height * 0.5f);
        float factorX = view.Width / ReferenceViewWidth;

        PlayerCharacter playerCharacter = game.Session.PlayerMain;
        int emeraldCount = game.Session.EmeraldCount;

        UpdateHeaderTexts(playerCharacter, emeraldCount);
        UpdateScoreAndRingsTexts();

        PositionLabel(_line1, _cachedLine1Width, centerX + _offsetLine1 * factorX, centerY + Line1OffsetY,
            HorizontalAlignment.Center);
        PositionLabel(_line2, _cachedLine2Width, centerX + _offsetLine2 * factorX, centerY + Line2OffsetY,
            HorizontalAlignment.Center);
        PositionLabel(_scoreText, _cachedScoreWidth, centerX + _offsetScore * factorX + ValueLabelOffsetX,
            centerY + ScoreRowOffsetY + ValueLabelOffsetY, HorizontalAlignment.Right);
        PositionLabel(_ringsText, _cachedRingsWidth, centerX + _offsetRings * factorX + ValueLabelOffsetX,
            centerY + RingsRowOffsetY + ValueLabelOffsetY, HorizontalAlignment.Right);

        float scoreX = centerX + _offsetScore * factorX;
        float ringsX = centerX + _offsetRings * factorX;
        GuiResultsLayout.PositionIcon(_scoreIcon, scoreX + RowIconOffsetX, centerY + ScoreRowOffsetY);
        GuiResultsLayout.PositionIcon(_ringsIcon, ringsX + RowIconOffsetX, centerY + RingsRowOffsetY);

        UpdateEmeraldSprites(game, centerX, centerY, emeraldCount);
    }

    /// <summary>
    ///     Hides the results overlay and begins the black fade-out back to the previous room.
    /// </summary>
    public bool OnFadeStartReturn()
    {
        _hidden = true;
        Visible = false;
        Game game = Game.Current;

        game.Fade.PerformBlack(FadeDirection.Out, 1, OnFadeEndReturn);
        return true;
    }

    private void FastForwardTally(Game game)
    {
        game.Session.ScoreCount += _ringBonus * RingScoreMultiplier;
        _totalScore += _ringBonus * RingScoreMultiplier;
        _ringBonus = 0;
    }

    private void UpdateMoveOrWaitExit(Game game)
    {
        _offsetLine1 = MathF.Min(_offsetLine1 + SpeedX, 0f);
        _offsetLine2 = MathF.Max(_offsetLine2 - SpeedX, 0f);
        _offsetScore = MathF.Max(_offsetScore - SpeedX, 0f);
        _offsetRings = MathF.Max(_offsetRings - SpeedX, 0f);

        if (--_stateTimer > 0) return;

        if (_state == SpecialResultsState.WaitExit)
        {
            _state = SpecialResultsState.Exit;
            game.Audio?.PlaySfx(_warpEnterSound);
            game.Fade.PerformWhite(FadeDirection.Out, 1, OnFadeStartReturn);
        }
        else
        {
            _state = SpecialResultsState.Tally;
        }
    }

    private void UpdateTally(Game game)
    {
        if (_ringBonus > 0)
        {
            _ringBonus--;
            _totalScore += RingScoreMultiplier;
            game.Session.ScoreCount += RingScoreMultiplier;

            if (game.FrameCounter % BeepIntervalFrames == 0) game.Audio?.PlaySfx(_beepSound);
            return;
        }

        if (game.Session.EmeraldCount == AllEmeraldsCount)
        {
            _stateTimer = 0;
            _state = SpecialResultsState.SuperMessage;
        }
        else
        {
            _stateTimer = WaitExitTimer;
            _state = SpecialResultsState.WaitExit;
        }

        game.Audio?.PlaySfx(_tallySound);
    }

    private void UpdateSuperMessage(Game game)
    {
        if (_stateTimer == 0)
        {
            if (game.IsBgmPlaying()) return;

            game.Audio?.PlayBgm(_allEmeraldsBgm);
        }

        _stateTimer = -1;
        _offsetLine1 = MathF.Max(_offsetLine1 - SpeedX * MoveOutSpeedMultiplier, OffsetLine1Start);
        _offsetLine2 = MathF.Min(_offsetLine2 + SpeedX * MoveOutSpeedMultiplier, OffsetLine2Start);

        if (!_offsetLine1.IsExactlyEqual(OffsetLine1Start) || !_offsetLine2.IsExactlyEqual(OffsetLine2Start))
            return;

        _messageSuper = true;
        _stateTimer = SuperMessageTimer;
        _state = SpecialResultsState.WaitExit;
    }

    private void UpdateHeaderTexts(PlayerCharacter playerCharacter, int emeraldCount)
    {
        if (_lastEmeraldCount == emeraldCount &&
            _lastPlayerCharacter == playerCharacter &&
            _lastMessageSuper == _messageSuper &&
            _lastMessageEmerald == MessageEmerald)
            return;

        _lastEmeraldCount = emeraldCount;
        _lastPlayerCharacter = playerCharacter;
        _lastMessageSuper = _messageSuper;
        _lastMessageEmerald = MessageEmerald;

        string playerText = GuiResultsLayout.GetCharacterText(playerCharacter);

        string line1;
        if (_messageSuper)
            line1 = string.Format(CultureInfo.InvariantCulture, Loc.GuiResultsSpecial.NowCanBe, playerText);
        else if (MessageEmerald)
            line1 = emeraldCount == AllEmeraldsCount
                ? string.Format(CultureInfo.InvariantCulture, Loc.GuiResultsSpecial.HasAllThe, playerText)
                : string.Format(CultureInfo.InvariantCulture, Loc.GuiResultsSpecial.GotA, playerText);
        else
            line1 = string.Empty;

        string line2;
        if (emeraldCount >= AllEmeraldsCount)
            line2 = _messageSuper
                ? string.Format(CultureInfo.InvariantCulture, Loc.GuiResultsSpecial.SuperName, playerText)
                : Loc.GuiResultsSpecial.ChaosEmeralds;
        else
            line2 = MessageEmerald
                ? Loc.GuiResultsSpecial.ChaosEmerald
                : Loc.GuiResultsSpecial.SpecialStage;

        SetLabelText(_line1, line1, ref _cachedLine1Width);
        SetLabelText(_line2, line2, ref _cachedLine2Width);
    }

    private void UpdateScoreAndRingsTexts()
    {
        if (_lastTotalScore != _totalScore)
        {
            _lastTotalScore = _totalScore;
            SetLabelText(_scoreText, _totalScore.ToString(CultureInfo.InvariantCulture), ref _cachedScoreWidth);
        }

        if (_lastRingBonus != _ringBonus)
        {
            _lastRingBonus = _ringBonus;
            SetLabelText(_ringsText, _ringBonus.ToString(CultureInfo.InvariantCulture), ref _cachedRingsWidth);
        }
    }

    private void UpdateEmeraldSprites(Game game, float centerX, float centerY, int emeraldCount)
    {
        bool emeraldVisible = game.FrameCounter % 2 == 0;
        int emeraldMaxCount = Math.Min(_emeralds.Length, EmeraldOffsets.Length);
        for (var i = 0; i < emeraldMaxCount; i++)
        {
            Sprite2D emerald = _emeralds[i];
            emerald.Visible = i < emeraldCount && emeraldVisible;
            emerald.Position = new Vector2(
                centerX + EmeraldOffsets[i].X,
                centerY + EmeraldsOffsetY + EmeraldOffsets[i].Y);
        }
    }

    private bool OnFadeEndReturn()
    {
        Game game = Game.Current;

        if (game.Audio is not null && game.Audio.IsSfxPlaying(_warpEnterSound)) return false;

        string? previousRoom = game.Session.PreviousRoomScene;
        game.ChangeScene(string.IsNullOrEmpty(previousRoom) || !ResourceLoader.Exists(previousRoom)
            ? game.Catalog.StartRoomScene
            : previousRoom);

        return true;
    }

    private static void SetLabelText(Label? label, string text, ref float cachedWidth)
    {
        if (label is null) return;

        label.Text = text;
        cachedWidth = label.GetMinimumSize().X;
        label.HorizontalAlignment = HorizontalAlignment.Left;
    }

    private static void PositionLabel(Label? label, float textWidth, float x, float y, HorizontalAlignment alignment)
    {
        if (label is null) return;

        float positionX = alignment switch
        {
            HorizontalAlignment.Center => MathF.Floor(x - textWidth * 0.5f),
            HorizontalAlignment.Right => MathF.Floor(x - textWidth),
            _ => MathF.Floor(x)
        };
        label.Position = new Vector2(positionX, y);
    }
}
