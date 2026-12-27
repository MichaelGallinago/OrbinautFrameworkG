using Framework.Camera;
using Framework.Core;
using Framework.Culling;
using Framework.Fade;
using Framework.GameObjects;
using Framework.Localization;
using Framework.Network;
using Framework.Objects.Continue;
using Framework.Player.Enums;
using Framework.Window;
using Godot;

namespace Framework.Rooms.Stages;

[GameObject]
public sealed partial class ContinueRoom : Node2D
{
    private const int DefaultTimeLeft = 659;
    private const int MaxDisplayTimeFrames = 600;
    private const int FramesPerSecond = 60;
    private const float MainCharacterOffsetY = 45f;
    private const float TailsBuddyOffsetX = 24f;
    private const float TailsBuddyOffsetY = 48f;
    private const float CpuTailsShiftX = 9f;
    private const float IconSpacingX = 20f;
    private const float IconHalfStepX = 10f;
    private const float IconShiftBiasX = 2f;
    private const float IconOffsetY = -20f;
    private const float RunOffScreenMargin = 64f;
    private const int TitleFontSize = 16;
    private const float TitleOffsetY = -54f;
    private const int DigitsFontSize = 11;
    private const float DigitsOffsetX = 1f;
    private const float DigitsOffsetY = 7f;
    private const float StarsOffsetY = 8f;

    private static readonly string[] CountdownStrings =
        ["00", "01", "02", "03", "04", "05", "06", "07", "08", "09", "10"];

    private readonly List<ContinueIcon> _continueIcons = [];
    private ContinueTailsBuddy? _characterBuddy;
    private ParentContinue? _characterMain;
    private int _continueCount;

    private float _lastHalfHeight;
    private float _lastHalfWidth;
    private bool _started;

    [Export] private AudioStream _bgmContinue = null!;
    [Export] private Font _largeFont = null!;
    [Export] private Font _digitsFont = null!;
    [Export] private PackedScene _sonicPrefab = null!;
    [Export] private PackedScene _tailsPrefab = null!;
    [Export] private PackedScene _knucklesPrefab = null!;
    [Export] private PackedScene _amyPrefab = null!;
    [Export] private PackedScene _tailsBuddyPrefab = null!;
    [Export] private PackedScene _continueIconPrefab = null!;

    public int TimeLeft { get; set; } = DefaultTimeLeft;

    [Export] public Texture2D StarsTexture { get; private set; } = null!;

    public void OnRoomStart()
    {
        StartContinue();
    }

    public void EarlyUpdatePost()
    {
        UpdateLayout();

        Game game = Game.Current;
        if (game.Fade.State != FadeState.None) return;

        if (_characterMain is not null && _characterMain.VelocityCharge != 0f)
        {
            if (_continueCount > 1 && _continueIcons.Count > 0)
            {
                ContinueIcon lastIcon = _continueIcons[^1];
                lastIcon.Animator.Timer = -1;
                lastIcon.Visible = game.FrameCounter % 2 == 0;
            }

            float bound = GetRunOffScreenBound();
            if (_characterMain.Position.X < bound ||
                (_characterBuddy is not null && _characterBuddy.Position.X < bound))
                return;

            if (game.Session.ContinueCount > 0)
                game.Session.ContinueCount--;
        }
        else if (game.AdvanceBaseStep)
        {
            if (--TimeLeft > 0)
            {
                QueueRedraw();
                return;
            }
        }
        else if (TimeLeft > 0)
        {
            QueueRedraw();
            return;
        }

        game.Audio?.StopBgm(1f);
        game.Fade.PerformBlack(FadeDirection.Out, 1, OnFadeLoadNextRoom);
    }

    public override void _Ready()
    {
        base._Ready();
        Position = Vector2.Zero;

        WindowManager.ResolutionChanged += OnResolutionChanged;

        Node? parent = GetParent();
        if (parent is not null && parent.IsNodeReady()) StartContinue();
    }

    public override void _ExitTree()
    {
        WindowManager.ResolutionChanged -= OnResolutionChanged;
        ExitTreeCore();
    }

    public override void _Draw()
    {
        View? view = Room.GetCurrentLocalView();
        float viewWidth = view?.Width ?? AspectRatio.ReferenceResolution.X;
        float viewHeight = view?.Height ?? AspectRatio.ReferenceResolution.Y;
        float halfWidth = viewWidth * 0.5f;
        float halfHeight = viewHeight * 0.5f;

        string title = Loc.ContinueRoom.Title;
        Vector2 titlePosition = GetTitleDrawPosition(halfWidth, halfHeight, title);
        DrawString(
            _largeFont,
            titlePosition,
            title,
            HorizontalAlignment.Left,
            -1,
            TitleFontSize,
            Colors.White);

        string timeText = TimeLeft >= MaxDisplayTimeFrames
            ? CountdownStrings[10]
            : CountdownStrings[Math.Clamp(TimeLeft / FramesPerSecond, 0, 9)];
        Vector2 timePosition = GetCountdownDrawPosition(halfWidth, halfHeight, timeText);
        DrawString(
            _digitsFont,
            timePosition,
            timeText,
            HorizontalAlignment.Left,
            -1,
            DigitsFontSize,
            Colors.White);

        DrawTexture(StarsTexture, GetStarsDrawPosition(halfWidth, halfHeight));
    }

    /// <summary>
    ///     Computes the baseline draw position for the CONTINUE title centred horizontally at <c>halfHeight + TitleOffsetY</c>.
    /// </summary>
    public Vector2 GetTitleDrawPosition(float halfWidth, float halfHeight, string title)
    {
        float textWidth = _largeFont.GetStringSize(title, fontSize: TitleFontSize).X;
        float ascent = _largeFont.GetAscent();
        return new Vector2(MathF.Floor(halfWidth - textWidth * 0.5f), halfHeight + TitleOffsetY + ascent);
    }

    /// <summary>
    ///     Computes the baseline draw position for the countdown digits centred between the two stars at <c>halfHeight + DigitsOffsetY</c>.
    /// </summary>
    public Vector2 GetCountdownDrawPosition(float halfWidth, float halfHeight, string timeText)
    {
        float timeTextWidth = _digitsFont.GetStringSize(timeText, fontSize: DigitsFontSize).X;
        float ascent = _digitsFont.GetAscent(DigitsFontSize);
        return new Vector2(
            MathF.Floor(halfWidth + DigitsOffsetX - timeTextWidth * 0.5f),
            halfHeight + DigitsOffsetY + ascent);
    }

    /// <summary>
    ///     Computes the top-left draw position for the continue stars sprite centred horizontally at <c>halfHeight + StarsOffsetY</c>.
    /// </summary>
    public Vector2 GetStarsDrawPosition(float halfWidth, float halfHeight) =>
        new(halfWidth - StarsTexture.GetWidth() * 0.5f, halfHeight + StarsOffsetY);

    private void OnResolutionChanged() => UpdateLayout();

    private void StartContinue()
    {
        if (_started) return;
        _started = true;

        Game game = Game.Current;

        _continueCount = game.Session.ContinueCount;

        View? view = Room.GetCurrentLocalView();
        float viewWidth = view?.Width ?? AspectRatio.ReferenceResolution.X;
        float viewHeight = view?.Height ?? AspectRatio.ReferenceResolution.Y;
        float halfWidth = viewWidth * 0.5f;
        float halfHeight = viewHeight * 0.5f;
        _lastHalfWidth = halfWidth;
        _lastHalfHeight = halfHeight;

        SpawnCharacters(game, halfWidth, halfHeight);
        SpawnIcons(halfWidth, halfHeight);

        game.Audio?.PlayBgm(_bgmContinue);

        game.Fade.PerformBlack(FadeDirection.In, 1);
    }

    private static T SpawnPrefab<T>(PackedScene? prefab, Node parent, float x, float y) where T : Node2D, new()
    {
        T instance = prefab is not null ? prefab.Instantiate<T>() : new T();
        instance.Position = new Vector2(x, y);
        if (!parent.IsNodeReady())
            parent.CallDeferred(Node.MethodName.AddChild, instance);
        else
            parent.AddChild(instance);
        return instance;
    }

    private void SpawnCharacters(Game game, float halfWidth, float halfHeight)
    {
        Node? parent = GetParent();
        if (parent is null) return;

        _characterMain = game.Session.PlayerMain switch
        {
            PlayerCharacter.Tails => SpawnPrefab<ContinueTails>(
                _tailsPrefab,
                parent,
                halfWidth,
                halfHeight + MainCharacterOffsetY),
            PlayerCharacter.Knuckles => SpawnPrefab<ContinueKnuckles>(
                _knucklesPrefab,
                parent,
                halfWidth,
                halfHeight + MainCharacterOffsetY),
            PlayerCharacter.Amy => SpawnPrefab<ContinueAmy>(
                _amyPrefab,
                parent,
                halfWidth,
                halfHeight + MainCharacterOffsetY),
            _ => SpawnPrefab<ContinueSonic>(_sonicPrefab, parent, halfWidth, halfHeight + MainCharacterOffsetY)
        };

        if (game.Session.PlayerCpu != PlayerCharacter.Tails) return;
        _characterMain.Position = new Vector2(_characterMain.Position.X - CpuTailsShiftX, _characterMain.Position.Y);
        _characterBuddy = SpawnPrefab<ContinueTailsBuddy>(
            _tailsBuddyPrefab,
            parent,
            halfWidth + TailsBuddyOffsetX,
            halfHeight + TailsBuddyOffsetY);
    }

    private void SpawnIcons(float halfWidth, float halfHeight)
    {
        Node? parent = GetParent();
        if (parent is null || _continueCount <= 1) return;

        float shift = Math.Max(_continueCount - 1, 0) * IconHalfStepX + IconShiftBiasX;
        for (var i = 0; i < _continueCount; i++)
        {
            ContinueIcon icon = SpawnPrefab<ContinueIcon>(
                _continueIconPrefab,
                parent,
                halfWidth + IconSpacingX * i - shift,
                halfHeight + IconOffsetY);
            _continueIcons.Add(icon);
        }
    }

    private void UpdateLayout()
    {
        if (!_started) return;

        View? view = Room.GetCurrentLocalView();
        float viewWidth = view?.Width ?? AspectRatio.ReferenceResolution.X;
        float viewHeight = view?.Height ?? AspectRatio.ReferenceResolution.Y;
        float halfWidth = viewWidth * 0.5f;
        float halfHeight = viewHeight * 0.5f;

        if (Mathf.IsEqualApprox(halfWidth, _lastHalfWidth) && Mathf.IsEqualApprox(halfHeight, _lastHalfHeight)) return;

        float deltaX = halfWidth - _lastHalfWidth;
        float deltaY = halfHeight - _lastHalfHeight;
        _lastHalfWidth = halfWidth;
        _lastHalfHeight = halfHeight;

        if (_characterMain is not null && !_characterMain.IsQueuedForDeletion())
            _characterMain.Position =
                new Vector2(_characterMain.Position.X + deltaX, _characterMain.Position.Y + deltaY);

        if (_characterBuddy is not null && !_characterBuddy.IsQueuedForDeletion())
            _characterBuddy.Position =
                new Vector2(_characterBuddy.Position.X + deltaX, _characterBuddy.Position.Y + deltaY);

        if (_continueIcons.Count > 0)
        {
            float shift = Math.Max(_continueCount - 1, 0) * IconHalfStepX + IconShiftBiasX;
            for (var i = 0; i < _continueIcons.Count; i++)
            {
                ContinueIcon icon = _continueIcons[i];
                if (!icon.IsQueuedForDeletion())
                    icon.Position = new Vector2(halfWidth + IconSpacingX * i - shift, halfHeight + IconOffsetY);
            }
        }

        QueueRedraw();
    }

    private float GetRunOffScreenBound()
    {
        if (!LanSession.IsActive || !Room.HasCurrent)
            return _lastHalfWidth * 2f + RunOffScreenMargin;

        int activeCount = Math.Min(LanSession.PlayerCount, CullingConstants.ViewCount);
        var maxWidth = 0f;
        for (var i = 0; i < activeCount; i++)
        {
            View? view = Room.Current.GetView(i);
            if (view is not null && view.Width > maxWidth)
                maxWidth = view.Width;
        }

        if (maxWidth <= 0f)
            maxWidth = AspectRatio.ReferenceResolution.X;

        return _lastHalfWidth + maxWidth * 0.5f + RunOffScreenMargin;
    }

    private bool OnFadeLoadNextRoom()
    {
        Game game = Game.Current;
        if (game.IsBgmPlaying()) return false;

        if (game.Session.CurrentSaveSlot >= 0)
            game.SaveData(game.Session.CurrentSaveSlot);

        if (TimeLeft <= 0 || _continueCount <= 0)
        {
            game.Session.ContinueCount = 0;
            game.Session.EmeraldCount = 0;
            game.ChangeScene(game.Catalog.StartRoomScene);
        }
        else
        {
            string target = !string.IsNullOrEmpty(game.Session.PreviousRoomScene) &&
                            ResourceLoader.Exists(game.Session.PreviousRoomScene)
                ? game.Session.PreviousRoomScene
                : game.Catalog.StartRoomScene;
            game.ChangeScene(target);
        }

        return true;
    }
}
