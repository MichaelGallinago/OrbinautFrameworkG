using Framework.Animations;
using Framework.Camera;
using Framework.Core;
using Framework.Culling;
using Framework.Fade;
using Framework.GameObjects;
using Framework.Localization;
using Framework.Rooms;
using Godot;

namespace Framework.Objects.Gui;

[GameObject(GameState.StopAll)]
public sealed partial class GuiTitleCard : Node2D
{
    private const int SpeedX = 16;
    private const int SpeedY = 16;
    private const int InitialOffsetZone = 288;
    private const int InitialOffsetZoneName = 256;
    private const int InitialOffsetAct = 320;
    private const int InitialOffsetBanner = -224;
    private const int BannerVisibleTimer = 8;
    private const int SpeedUpTimer = 96;
    private const int ExitStartTimer = 120;
    private const int DestroyTimer = 152;
    private const int OverlayLayerOffset = 10;
    private const int SpeedUpMultiplier = 2;
    private const float ReferenceViewWidth = 320f;
    private const float ReferenceViewHeight = 224f;
    private const float BannerOriginOffsetX = -32f;
    private const float BannerOriginOffsetY = -152f;
    private const float ActOriginOffsetX = -11f;
    private const float ActOriginOffsetY = -16f;
    private const float BannerPositionOffsetX = -64f;
    private const float BannerPositionOffsetY = -24f;
    private const float ZoneTextOffsetX = 104f;
    private const float ZoneTextOffsetY = 4f;
    private const float ZoneNameOffsetX = 129f;
    private const float ZoneNameOffsetY = 26f;
    private const float ActIconOffsetX = 117f;
    private const float ActIconOffsetY = 12f;
    private const int LargeFontSize = 16;

    private static readonly StringName FontName = "font";
    private static readonly StringName FontSizeName = "font_size";

    private int _lastActIndex = -1;
    private string? _lastZoneName;
    private float _offsetAct = InitialOffsetAct;
    private float _offsetBanner = InitialOffsetBanner;
    private float _offsetZone = InitialOffsetZone;
    private float _offsetZoneName = InitialOffsetZoneName;
    private float _speedX = SpeedX;
    private float _speedY = SpeedY;
    private float _zoneNameWidth;
    private float _zoneTextWidth;

    [Export] private CanvasLayer _canvasLayer = null!;
    [Export] private Sprite2D _bannerIcon = null!;
    [Export] private Sprite2D _actIcon = null!;
    [Export] private Label _zoneNameText = null!;
    [Export] private Label _zoneText = null!;
    [Export] private SpriteFrames _bannerFrames = null!;
    [Export] private SpriteFrames _actFrames = null!;
    [Export] private Font _largeFont = null!;

    public int Timer { get; private set; }

    public void EarlyUpdatePost()
    {
        Game game = Game.Current;
        if (!game.AdvanceBaseStep) return;

        if (Timer <= SpeedUpTimer)
            UpdateSlideIn(game);
        else if (!UpdateSlideOut(game))
            return;

        Timer++;
    }

    public override void _Ready()
    {
        Game game = Game.Current;
        if (game.Session.StageTransitionData is null)
            game.Fade.PerformBlack(FadeDirection.Out, 0);

        _canvasLayer.Layer = FadeLayer.OverlayLayer + OverlayLayerOffset;
        _canvasLayer.Visible = false;

        _bannerIcon.Centered = false;
        _bannerIcon.Offset = new Vector2(BannerOriginOffsetX, BannerOriginOffsetY);
        _bannerIcon.Texture = _bannerFrames.GetFrameTexture(Animator.DefaultAnimationName, 0);

        _actIcon.Centered = false;
        _actIcon.Offset = new Vector2(ActOriginOffsetX, ActOriginOffsetY);
        _actIcon.Texture = _actFrames.GetFrameTexture(Animator.DefaultAnimationName, 0);

        _zoneNameText.HorizontalAlignment = HorizontalAlignment.Right;
        _zoneNameText.AddThemeFontOverride(FontName, _largeFont);
        _zoneNameText.AddThemeFontSizeOverride(FontSizeName, LargeFontSize);

        _zoneText.HorizontalAlignment = HorizontalAlignment.Right;
        _zoneText.Text = Loc.Gui.Zone;
        _zoneText.AddThemeFontOverride(FontName, _largeFont);
        _zoneText.AddThemeFontSizeOverride(FontSizeName, LargeFontSize);
        _zoneTextWidth = _zoneText.GetMinimumSize().X;

        View? view = Room.GetCurrentLocalView();
        if (view is not null)
            UpdateLayout(game, view);
    }

    public override void _Process(double delta)
    {
        Game game = Game.Current;

        View? view = Room.GetCurrentLocalView();
        if (view is null || !view.Visible) return;

        UpdateLayout(game, view);

        _canvasLayer.Visible = Timer >= BannerVisibleTimer;
    }

    private void UpdateSlideIn(Game game)
    {
        switch (Timer)
        {
            case SpeedUpTimer:
            {
                _speedX *= SpeedUpMultiplier;
                _speedY *= SpeedUpMultiplier;

                if (game.Fade.State == FadeState.PlainColour)
                    FadeWithStoppingObjects(game);
                else
                    AdjustViewsToStageBounds();
                break;
            }
            case >= BannerVisibleTimer:
                _offsetBanner = MathF.Min(_offsetBanner + _speedY, 0);
                _offsetZoneName = MathF.Max(_offsetZoneName - _speedX, 0);
                _offsetZone = MathF.Max(_offsetZone - _speedX, 0);
                _offsetAct = MathF.Max(_offsetAct - _speedX, 0);
                break;
        }
    }

    private bool UpdateSlideOut(Game game)
    {
        switch (Timer)
        {
            case DestroyTimer:
                Destroy();
                game.AllowPause = true;
                return false;
            case >= ExitStartTimer:
                _offsetZoneName -= _speedX;
                _offsetZone += _speedX;
                _offsetAct += _speedX;
                break;
            default:
                _offsetBanner -= _speedY;
                break;
        }

        return true;
    }

    private void FadeWithStoppingObjects(Game game)
    {
        game.Fade.PerformBlack(FadeDirection.In, 1);
        MaxAllowedGameState = GameState.StopObjects;
    }

    private static void AdjustViewsToStageBounds()
    {
        for (var i = 0; i < CullingConstants.ViewCount; i++)
        {
            View? view = Room.Current.GetView(i);
            if (view is null || !view.Visible) continue;

            view.Data.CameraBoundSpeed = Room.ActTransitionBoundSpeed;
            view.Data.AllowUpdates = true;
        }
    }

    private void UpdateLayout(Game game, View view)
    {
        float centerX = MathF.Floor(view.Width * 0.5f);
        float centerY = MathF.Floor(view.Height * 0.5f);
        float factorX = view.Width / ReferenceViewWidth;
        float factorY = view.Height / ReferenceViewHeight;

        UpdateBannerIcon(centerX, centerY, factorY);
        UpdateZoneNameText(game, centerX, factorX, centerY);
        PositionRightAlignedLabel(_zoneText, _zoneTextWidth, centerX, centerY, factorX,
            ZoneTextOffsetX, ZoneTextOffsetY, _offsetZone);
        UpdateActIcon(game, centerX, factorX, centerY);
    }

    private void UpdateBannerIcon(float centerX, float centerY, float factorY) =>
        _bannerIcon.Position = new Vector2(
            centerX + BannerPositionOffsetX,
            centerY + BannerPositionOffsetY + _offsetBanner * factorY);

    private void UpdateZoneNameText(Game game, float centerX, float factorX, float centerY)
    {
        string zoneName = game.Stage.ZoneName;
        if (!string.Equals(_lastZoneName, zoneName, StringComparison.Ordinal))
        {
            _lastZoneName = zoneName;
            _zoneNameText.Text = zoneName;
            _zoneNameWidth = _zoneNameText.GetMinimumSize().X;
        }

        PositionRightAlignedLabel(_zoneNameText, _zoneNameWidth, centerX, centerY, factorX,
            ZoneNameOffsetX, ZoneNameOffsetY, _offsetZoneName);
    }

    private static void PositionRightAlignedLabel(
        Label label, float width, float centerX, float centerY, float factorX,
        float baseOffsetX, float baseOffsetY, float slideOffsetX) =>
        label.Position = new Vector2(centerX + baseOffsetX + slideOffsetX * factorX - width, centerY - baseOffsetY);

    private void UpdateActIcon(Game game, float centerX, float factorX, float centerY)
    {
        if (_lastActIndex != game.Stage.ActIndex)
        {
            _lastActIndex = game.Stage.ActIndex;
            int maxFrame = Math.Max(_actFrames.GetFrameCount(Animator.DefaultAnimationName), 1) - 1;
            int actFrame = Math.Clamp(game.Stage.ActIndex, 0, maxFrame);
            Texture2D? actTexture = _actFrames.GetFrameTexture(Animator.DefaultAnimationName, actFrame);
            if (actTexture is not null && _actIcon.Texture != actTexture)
                _actIcon.Texture = actTexture;
        }

        _actIcon.Position = new Vector2(centerX + ActIconOffsetX + _offsetAct * factorX, centerY + ActIconOffsetY);
    }
}
