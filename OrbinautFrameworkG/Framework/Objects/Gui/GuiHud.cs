using System.Globalization;
using Framework.Animations;
using Framework.Camera;
using Framework.Core;
using Framework.GameObjects;
using Framework.Network;
using Framework.Rooms;
using Framework.Rooms.StageDirectors;
using Framework.Utilities;
using Framework.Window;
using Godot;

namespace Framework.Objects.Gui;

/// <summary>
///     Head-up display managing score, time, rings, and lives UI rendering.
/// </summary>
[GameObject(GameState.StopObjects)]
public sealed partial class GuiHud : Node2D
{
    private const int ScoreOffsetX = 36;
    private const int ScoreOffsetY = 14;
    private const int ScoreTextOffsetX = 77;
    private const int TimeOffsetX = 32;
    private const int TimeOffsetY = 30;
    private const int TimeTextOffsetX = 25;
    private const int RingsOffsetX = 36;
    private const int RingsOffsetY = 46;
    private const int RingsTextOffsetX = 53;
    private const int LivesOffsetX = 40;
    private const int LivesOffsetY = -16;
    private const int LivesTextOffsetX = 25;
    private const int TimerLowFrames = 32400;
    private const int DigitsFontSize = 11;
    private const int SmallDigitsFontSize = 7;
    private const int DynamicFrameInterval = 8;
    private const int LabelVerticalOffset = -5;
    private const int LivesLabelVerticalOffset = 1;

    private static readonly StringName FontThemeName = "font";
    private static readonly StringName FontSizeThemeName = "font_size";

    private readonly GuiHudTimer _timer = new();

    private int _lastLives = -1;
    private int _lastLivesOffset = int.MinValue;
    private int _lastRings = -1;
    private int _lastRingsOffset = int.MinValue;
    private SafeAreaInsets _lastSafeAreaInsets;
    private int _lastScore = -1;
    private int _lastScoreOffset = int.MinValue;
    private int _lastTargetLivesFrame = -1;
    private int _lastTargetRingsFrame = -1;
    private int _lastTargetTimeFrame = -1;
    private int _lastTimeOffset = int.MinValue;
    private string _lastTimerString = string.Empty;
    private float _lastViewHeight = float.NaN;
    private bool _lastViewVisible;
    private float _lastViewX = float.NaN;
    private float _lastViewY = float.NaN;

    private HudElementSlot _livesSlot;
    private string _livesString = string.Empty;
    private HudElementSlot _ringsSlot;
    private string _ringsString = string.Empty;
    private HudElementSlot _scoreSlot;
    private string _scoreString = string.Empty;
    private HudElementSlot _timeSlot;

    [Export] private SpriteFrames _scoreFrames = null!;
    [Export] private SpriteFrames _timeFrames = null!;
    [Export] private SpriteFrames _ringsFrames = null!;
    [Export] private SpriteFrames _livesFrames = null!;
    [Export] private Font _digitsFont = null!;
    [Export] private Font _digitsSmallFont = null!;
    [Export] private Sprite2D _scoreIcon = null!;
    [Export] private Sprite2D _timeIcon = null!;
    [Export] private Sprite2D _ringsIcon = null!;
    [Export] private Sprite2D _livesIcon = null!;
    [Export] private Label _scoreText = null!;
    [Export] private Label _timeText = null!;
    [Export] private Label _ringsText = null!;
    [Export] private Label _livesText = null!;

    /// <summary>
    ///     Whether the stage timer advances each frame.
    /// </summary>
    public bool UpdateTimer { get; private set; } = true;

    /// <summary>
    ///     Local frame timer counter.
    /// </summary>
    public int LocalTimer { get; private set; }

    /// <summary>
    ///     Alternating 0/1 frame index used for flashing HUD icons.
    /// </summary>
    public int DynamicFrame { get; private set; }

    /// <summary>
    ///     Formatted time display string.
    /// </summary>
    public string TimerString => _timer.Text;

    /// <summary>
    ///     Horizontal offset for the score element.
    /// </summary>
    public int ScoreOffset { get; set; }

    /// <summary>
    ///     Horizontal offset for the time element.
    /// </summary>
    public int TimeOffset { get; set; }

    /// <summary>
    ///     Horizontal offset for the rings' element.
    /// </summary>
    public int RingsOffset { get; set; }

    /// <summary>
    ///     Horizontal offset for the lives' element.
    /// </summary>
    public int LivesOffset { get; set; }

    public void OnRoomStart()
    {
        ApplyPalettes();
        _lastViewVisible = false;
        UpdateLayout();
    }

    public void EarlyUpdatePost()
    {
        Game game = Game.Current;
        if (!game.AdvanceBaseStep) return;

        if (UpdateTimer)
            LocalTimer = game.FrameCounter;

        DynamicFrame = ((game.FrameCounter - 1) / DynamicFrameInterval) & 1;

        UpdateTimerString();
        _timeSlot.SyncCachedTextIfChanged(TimerString);
    }

    public override void _Ready()
    {
        Game.Current.Stage.GuiHud = this;
        SetProcess(false);

        _scoreSlot.Configure(_scoreIcon, _scoreFrames, _scoreText, _digitsFont, DigitsFontSize,
            HorizontalAlignment.Right);
        _timeSlot.Configure(_timeIcon, _timeFrames, _timeText, _digitsFont, DigitsFontSize,
            HorizontalAlignment.Left);
        _ringsSlot.Configure(_ringsIcon, _ringsFrames, _ringsText, _digitsFont, DigitsFontSize,
            HorizontalAlignment.Right);
        _livesSlot.Configure(_livesIcon, _livesFrames, _livesText, _digitsSmallFont, SmallDigitsFontSize,
            HorizontalAlignment.Right);

        ApplyPalettes();
        UpdateTimerString();
        UpdateLayout();
    }

    public override void _ExitTree()
    {
        if (Game.HasCurrent && Game.Current.Stage.GuiHud == this)
            Game.Current.Stage.GuiHud = null;
        ExitTreeCore();
    }

    /// <summary>
    ///     Updates the HUD root position and element layout for the active camera view.
    /// </summary>
    public void UpdateHudLayout() => UpdateLayout();

    /// <summary>
    ///     Stops updating the HUD timer counter.
    /// </summary>
    public void StopTimer() => UpdateTimer = false;

    public void ApplyPalettes()
    {
        Material = StageDirector.ObjectPaletteMaterial;
        UseParentMaterial = false;

        _scoreIcon.UseParentMaterial = true;
        _timeIcon.UseParentMaterial = true;
        _ringsIcon.UseParentMaterial = true;
        _scoreText.UseParentMaterial = true;
        _timeText.UseParentMaterial = true;
        _ringsText.UseParentMaterial = true;
        _livesText.UseParentMaterial = true;

        ShaderMaterial? playerMaterial = StageDirector.PlayerPaletteMaterial;
        _livesIcon.Material = playerMaterial;
        _livesIcon.UseParentMaterial = playerMaterial is null;
    }

    private void UpdateTimerString() => _timer.Update(LocalTimer, Game.Current.Rules.CdTimer);

    private void UpdateLayout()
    {
        Game game = Game.Current;
        bool statsChanged = RefreshStatStrings(game);
        View? view = Room.GetCurrentLocalView();
        if (view is null || !view.Visible)
        {
            ApplyHiddenViewTexts(statsChanged);
            return;
        }

        float viewX = view.FinalX;
        float viewY = view.FinalY;
        if (!viewX.IsExactlyEqual(_lastViewX) || !viewY.IsExactlyEqual(_lastViewY))
        {
            _lastViewX = viewX;
            _lastViewY = viewY;
            Position = new Vector2(viewX, viewY);
        }

        float viewHeight = view.Height;
        SafeAreaInsets safe = WindowManager.SafeAreaInsets;

        int targetTimeFrame = LocalTimer < TimerLowFrames ? 0 : DynamicFrame;
        int targetRingsFrame = game.Session.PlayerRings > 0 ? 0 : DynamicFrame;
        int targetLivesFrame = ResolveTargetLivesFrame(game, view);

        if (!statsChanged &&
            !HasLayoutChanged(viewHeight, safe, targetTimeFrame, targetRingsFrame, targetLivesFrame))
            return;

        _lastViewHeight = viewHeight;
        _lastViewVisible = true;
        _lastSafeAreaInsets = safe;
        _lastScoreOffset = ScoreOffset;
        _lastTimeOffset = TimeOffset;
        _lastRingsOffset = RingsOffset;
        _lastLivesOffset = LivesOffset;
        _lastTargetTimeFrame = targetTimeFrame;
        _lastTargetRingsFrame = targetRingsFrame;
        _lastTargetLivesFrame = targetLivesFrame;

        UpdateHudElements(viewHeight, safe, targetTimeFrame, targetRingsFrame, targetLivesFrame);
    }

    private bool HasLayoutChanged(
        float viewHeight,
        SafeAreaInsets safe,
        int targetTimeFrame,
        int targetRingsFrame,
        int targetLivesFrame)
    {
        bool viewChanged =
            !viewHeight.IsExactlyEqual(_lastViewHeight) ||
            !_lastViewVisible ||
            safe != _lastSafeAreaInsets;
        bool offsetsChanged = ScoreOffset != _lastScoreOffset || TimeOffset != _lastTimeOffset ||
                              RingsOffset != _lastRingsOffset || LivesOffset != _lastLivesOffset;
        bool framesChanged = targetTimeFrame != _lastTargetTimeFrame ||
                             targetRingsFrame != _lastTargetRingsFrame ||
                             targetLivesFrame != _lastTargetLivesFrame ||
                             _scoreSlot.LastFrame != 0;
        return viewChanged || offsetsChanged || framesChanged;
    }

    private bool RefreshStatStrings(Game game)
    {
        var changed = false;
        if (game.Session.ScoreCount != _lastScore)
        {
            _lastScore = game.Session.ScoreCount;
            _scoreString = _lastScore.ToString(CultureInfo.InvariantCulture);
            changed = true;
        }

        if (game.Session.PlayerRings != _lastRings)
        {
            _lastRings = game.Session.PlayerRings;
            _ringsString = _lastRings.ToString(CultureInfo.InvariantCulture);
            changed = true;
        }

        if (game.Session.LifeCount != _lastLives)
        {
            _lastLives = game.Session.LifeCount;
            _livesString = _lastLives.ToString(CultureInfo.InvariantCulture);
            changed = true;
        }

        if (!string.Equals(TimerString, _lastTimerString, StringComparison.Ordinal))
        {
            _lastTimerString = TimerString;
            changed = true;
        }

        return changed;
    }

    private void ApplyHiddenViewTexts(bool textChanged)
    {
        if (!_lastViewVisible && !textChanged) return;

        _lastViewVisible = false;
        _scoreSlot.SetHiddenText(_scoreString);
        _timeSlot.SetHiddenText(TimerString);
        _ringsSlot.SetHiddenText(_ringsString);
        _livesSlot.SetHiddenText(_livesString);
    }

    private static int ResolveTargetLivesFrame(Game game, View view) =>
        LanSession.IsActive
            ? (int)LanSession.GetSlotCharacter(Room.Current.LocalPlayerIndex)
            : view.Index > 0
                ? (int)game.Session.PlayerCpu
                : (int)game.Session.PlayerMain;

    private void UpdateHudElements(
        float viewHeight,
        SafeAreaInsets safe,
        int targetTimeFrame,
        int targetRingsFrame,
        int targetLivesFrame)
    {
        float safeLeftX = safe.Left;
        float safeTopY = safe.Top;
        float safeBottomY = viewHeight - safe.Bottom;

        float scoreX = safeLeftX + ScoreOffsetX + ScoreOffset;
        float scoreY = safeTopY + ScoreOffsetY;
        _scoreSlot.Update(0, scoreX, scoreY, _scoreString, scoreX + ScoreTextOffsetX, scoreY + LabelVerticalOffset);

        float timeX = safeLeftX + TimeOffsetX + TimeOffset;
        float timeY = safeTopY + TimeOffsetY;
        _timeSlot.Update(targetTimeFrame, timeX, timeY, TimerString, timeX + TimeTextOffsetX,
            timeY + LabelVerticalOffset);

        float ringsX = safeLeftX + RingsOffsetX + RingsOffset;
        float ringsY = safeTopY + RingsOffsetY;
        _ringsSlot.Update(targetRingsFrame, ringsX, ringsY, _ringsString, ringsX + RingsTextOffsetX,
            ringsY + LabelVerticalOffset);

        float livesX = safeLeftX + LivesOffsetX + LivesOffset;
        float livesY = safeBottomY + LivesOffsetY;
        _livesSlot.Update(targetLivesFrame, livesX, livesY, _livesString, livesX + LivesTextOffsetX,
            livesY + LivesLabelVerticalOffset);
    }

    private struct HudElementSlot
    {
        private Sprite2D _icon;
        private SpriteFrames _frames;
        private Label _label;
        private HorizontalAlignment _alignment;
        private Vector2 _iconPosition;
        private string _cachedText;
        private float _cachedWidth;
        private Vector2 _textPosition;

        public int LastFrame { get; private set; }

        public void Configure(
            Sprite2D icon,
            SpriteFrames frames,
            Label label,
            Font? font,
            int fontSize,
            HorizontalAlignment alignment)
        {
            _icon = icon;
            _frames = frames;
            _label = label;
            _alignment = alignment;
            LastFrame = -1;
            _iconPosition = new Vector2(float.NaN, float.NaN);
            _cachedText = string.Empty;
            _cachedWidth = 0f;
            _textPosition = new Vector2(float.NaN, float.NaN);

            icon.Offset = OriginSpriteFrames.GetCenterOffset(frames);
            icon.Texture ??= frames.GetFrameTexture(Animator.DefaultAnimationName, 0);

            label.HorizontalAlignment = alignment;
            if (font is not null) label.AddThemeFontOverride(FontThemeName, font);
            label.AddThemeFontSizeOverride(FontSizeThemeName, fontSize);
        }

        public void Update(int frame, float iconX, float iconY, string text, float textX, float textY)
        {
            SetIconFrame(frame);

            if (!_iconPosition.X.IsExactlyEqual(iconX) || !_iconPosition.Y.IsExactlyEqual(iconY))
            {
                _iconPosition = new Vector2(iconX, iconY);
                _icon.Position = _iconPosition;
            }

            UpdateText(text, textX, textY);
        }

        public void SyncCachedTextIfChanged(string text)
        {
            if (string.Equals(_cachedText, text, StringComparison.Ordinal)) return;

            _label.Text = text;
            _cachedText = text;
        }

        public readonly void SetHiddenText(string text) => _label.Text = text;

        private void SetIconFrame(int frame)
        {
            if (LastFrame == frame) return;

            StringName anim = Animator.DefaultAnimationName;
            int count = _frames.GetFrameCount(anim);
            if (count == 0) return;

            Texture2D? texture = _frames.GetFrameTexture(anim, Math.Clamp(frame, 0, count - 1));
            if (texture is null) return;

            LastFrame = frame;
            if (_icon.Texture != texture)
                _icon.Texture = texture;

            if (_frames is OriginSpriteFrames origin && _icon.Offset != origin.CenterOffset)
                _icon.Offset = origin.CenterOffset;
        }

        private void UpdateText(string text, float x, float y)
        {
            var textChanged = false;
            bool isRightAligned = _alignment == HorizontalAlignment.Right;
            if (!string.Equals(_cachedText, text, StringComparison.Ordinal) ||
                (isRightAligned && _cachedWidth == 0f && text.Length > 0))
            {
                _cachedText = text;
                _label.Text = text;
                if (isRightAligned)
                    _cachedWidth = _label.GetMinimumSize().X;
                textChanged = true;
            }

            float positionX = isRightAligned ? x - _cachedWidth : x;
            if (!textChanged && _textPosition.X.IsExactlyEqual(positionX) && _textPosition.Y.IsExactlyEqual(y)) return;

            _textPosition = new Vector2(positionX, y);
            _label.Position = _textPosition;
        }
    }
}
