using Framework.Background;
using Framework.Camera;
using Framework.Core;
using Framework.Fade;
using Framework.GameObjects;
using Framework.Input;
using Framework.Localization;
using Framework.Player.Enums;
using Framework.Social;
using Framework.Utilities;
using Godot;

namespace Framework.Rooms.Stages;

[GameObject]
public partial class BonusStage : Node2D
{
    private const int RingsPerPress = 10;
    private const int MaxPlayerRings = 999;
    private const int ContinueRingThreshold = 50;
    private const float Action1PromptOffsetY = -16f;
    private const float Action2PromptOffsetY = -6f;
    private const float LeavePromptOffsetY = 26f;

    private static readonly ShieldType[] ShieldChoices =
        [ShieldType.Normal, ShieldType.Fire, ShieldType.Bubble, ShieldType.Lightning];

    private bool _started;
    private WaveTitleCache _titleCache;
    [Export] private AudioStream _bgmBonus = null!;
    [Export] private AudioStream _sfxContinue = null!;
    [Export] private AudioStream _sfxShield = null!;
    [Export] private AudioStream _sfxShieldFire = null!;
    [Export] private AudioStream _sfxShieldBubble = null!;
    [Export] private AudioStream _sfxShieldLightning = null!;
    [Export] private AudioStream _sfxRingLeft = null!;
    [Export] private AudioStream _sfxRingRight = null!;
    [Export] private Font _smallFont = null!;

    public int RingsEarned { get; private set; }
    public bool ContinueEarned { get; private set; }

    public virtual void OnRoomStart()
    {
        if (_started) return;
        _started = true;
        StartStage();
    }

    public virtual void EarlyUpdatePost()
    {
        if (!_started)
        {
            _started = true;
            StartStage();
        }

        QueueRedraw();

        Game game = Game.Current;
        if (game.Fade.State != FadeState.None) return;

        InputFrame input = game.Input.Check(0);

        if (input.IsPressed(InputAction.Action1))
        {
            game.Audio?.PlayRing(_sfxRingRight, _sfxRingLeft);

            RingsEarned += RingsPerPress;
            game.Session.PlayerRings = Math.Min(game.Session.PlayerRings + RingsPerPress, MaxPlayerRings);

            if (!ContinueEarned && RingsEarned >= ContinueRingThreshold)
            {
                ContinueEarned = true;
                game.Session.ContinueCount++;
                game.Audio?.PlaySfx(_sfxContinue);
            }
        }
        else if (input.IsPressed(InputAction.Action2))
        {
            ShieldType shield = ShieldChoices[GameRandom.Range(0, ShieldChoices.Length - 1)];

            for (var i = 0; i < Room.PlayerMaxCount; i++)
                game.Session.SetPlayerShield(i, shield);

            AudioStream? sfx = shield switch
            {
                ShieldType.Normal => _sfxShield,
                ShieldType.Fire => _sfxShieldFire,
                ShieldType.Bubble => _sfxShieldBubble,
                ShieldType.Lightning => _sfxShieldLightning,
                _ => null
            };

            if (sfx is not null)
                game.Audio?.PlaySfx(sfx);
        }
        else if (input.IsPressed(InputAction.Start))
        {
            game.Audio?.StopBgm(1f);
            game.Fade.PerformBlack(FadeDirection.Out, 1, OnFadeReturnToStage);
        }
    }

    public override void _Ready() => Position = Vector2.Zero;

    public override void _Draw()
    {
        View? view = Room.GetCurrentLocalView();
        float viewWidth = view?.Width ?? AspectRatio.ReferenceResolution.X;
        float viewHeight = view?.Height ?? AspectRatio.ReferenceResolution.Y;
        float centerX = viewWidth * 0.5f;
        float halfHeight = viewHeight * 0.5f;

        _titleCache.DrawTitle(
            this,
            _smallFont,
            Loc.BonusStage.Title,
            centerX,
            Game.Current.FrameCounter,
            WaveTitleCache.TitleCharacterSpacing);

        WaveTitleCache.DrawCentered(
            this, _smallFont, Loc.BonusStage.PressAction1, centerX, halfHeight + Action1PromptOffsetY);
        WaveTitleCache.DrawCentered(
            this, _smallFont, Loc.BonusStage.PressAction2, centerX, halfHeight + Action2PromptOffsetY);
        WaveTitleCache.DrawCentered(
            this, _smallFont, Loc.BonusStage.PressStart, centerX, halfHeight + LeavePromptOffsetY);
    }

    public static bool OnFadeReturnToStage()
    {
        Game game = Game.Current;
        if (game.IsBgmPlaying()) return false;

        string target = !string.IsNullOrEmpty(game.Session.PreviousRoomScene) &&
                        ResourceLoader.Exists(game.Session.PreviousRoomScene)
            ? game.Session.PreviousRoomScene
            : game.Catalog.StartRoomScene;
        game.ChangeScene(target);

        return true;
    }

    private void StartStage()
    {
        Game game = Game.Current;
        game.Audio?.PlayBgm(_bgmBonus);
        game.Fade.PerformBlack(FadeDirection.In, 1);

        DiscordRpcSystem.SetBonusStage(Room.Current.PlayerCount);

        BackgroundRoot.EnsureBuilt(Room.Current);
    }
}
