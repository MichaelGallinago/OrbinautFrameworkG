using Framework.Background;
using Framework.Camera;
using Framework.Core;
using Framework.Deformation;
using Framework.Fade;
using Framework.GameObjects;
using Framework.Input;
using Framework.Localization;
using Framework.Social;
using Godot;
using GuiResultsSpecial = Framework.Objects.Gui.GuiResultsSpecial;

namespace Framework.Rooms.Stages;

[GameObject(GameState.StopAll)]
public sealed partial class SpecialStage : Node2D
{
    private const int MaxEmeraldCount = 7;
    private const int FadeOutDuration = 3;
    private const int EmeraldFlashPeriod = 20;
    private const int EmeraldFlashVisibleDuration = 10;
    private const float ReflectionDeformationSpeed = 0.25f;
    private const float GotEmeraldOffsetY = 84f;
    private const float PressActionOffsetY = 64f;
    private const float PressStartOffsetY = 74f;
    private const string ReflectionParallaxName = "Reflection";

    private WaveTitleCache _titleCache;

    [Export] private AudioStream _bgmSpecial = null!;
    [Export] private AudioStream _bgmEmerald = null!;
    [Export] private AudioStream _sfxWarpExit = null!;
    [Export] private Font _smallFont = null!;
    [Export] private PackedScene _resultsSpecialPrefab = null!;

    public SpecialStageState State { get; set; } = SpecialStageState.Idle;

    public void OnRoomStart()
    {
        Game game = Game.Current;
        Node roomRoot = Room.Current;

        var backgroundRoot = BackgroundRoot.Find(roomRoot);
        Parallax? reflection = backgroundRoot?.GetParallax(ReflectionParallaxName);
        reflection?.ConfigureDeformation(DeformationDataTable.Lbz1, 1f, ReflectionDeformationSpeed);

        game.Audio?.PlayBgm(_bgmSpecial);
        game.Fade.PerformWhite(FadeDirection.In, 1);

        DiscordRpcSystem.SetSpecialStage(Room.Current.PlayerCount);
    }

    public void EarlyUpdatePost()
    {
        Game game = Game.Current;
        if (game.Fade.State != FadeState.None ||
            game.Fade.Direction != FadeDirection.None ||
            State == SpecialStageState.Results) return;

        QueueRedraw();

        InputFrame input = game.Input.Check(0);

        if (State == SpecialStageState.Idle)
        {
            if (input.IsPressed(InputAction.Action1))
            {
                State = input.IsDown(InputAction.Action2) ? SpecialStageState.AllEmeralds : SpecialStageState.Emerald;
                game.Audio?.PlayBgm(_bgmEmerald);
                QueueRedraw();
            }
            else if (input.IsPressed(InputAction.Start))
            {
                game.Audio?.StopBgm(1f);
                game.Audio?.PlaySfx(_sfxWarpExit);
                game.Fade.PerformWhite(FadeDirection.Out, FadeOutDuration, StartResults);
            }
        }
        else if (game.Audio is not null && !game.Audio.IsBgmPlaying())
        {
            game.Audio.PlaySfx(_sfxWarpExit);
            game.Fade.PerformWhite(FadeDirection.Out, FadeOutDuration, StartResults);
        }
    }

    public override void _Ready() => Position = Vector2.Zero;

    public override void _Draw()
    {
        if (State == SpecialStageState.Results) return;

        View? view = Room.GetCurrentLocalView();
        float viewWidth = view?.Width ?? AspectRatio.ReferenceResolution.X;
        float viewHeight = view?.Height ?? AspectRatio.ReferenceResolution.Y;
        float centerX = viewWidth * 0.5f;
        float halfHeight = viewHeight * 0.5f;
        int frame = Game.Current.FrameCounter;

        _titleCache.DrawTitle(this, _smallFont, Loc.SpecialStage.Title, centerX, frame);

        if (State >= SpecialStageState.Emerald)
        {
            if (frame % EmeraldFlashPeriod >= EmeraldFlashVisibleDuration) return;
            string message = State == SpecialStageState.Emerald
                ? Loc.SpecialStage.GotEmerald
                : Loc.SpecialStage.GotAllEmeralds;
            WaveTitleCache.DrawCentered(this, _smallFont, message, centerX, halfHeight + GotEmeraldOffsetY);
        }
        else
        {
            WaveTitleCache.DrawCentered(
                this, _smallFont, Loc.SpecialStage.PressAction, centerX, halfHeight + PressActionOffsetY);
            WaveTitleCache.DrawCentered(
                this, _smallFont, Loc.SpecialStage.PressStart, centerX, halfHeight + PressStartOffsetY);
        }
    }

    public bool StartResults()
    {
        Game game = Game.Current;

        if (game.Audio is not null && game.Audio.IsSfxPlaying(_sfxWarpExit)) return false;

        SpecialStageState previousState = State;
        game.Session.EmeraldCount = State switch
        {
            SpecialStageState.Emerald => Math.Min(game.Session.EmeraldCount + 1, MaxEmeraldCount),
            SpecialStageState.AllEmeralds => MaxEmeraldCount,
            _ => game.Session.EmeraldCount
        };

        State = SpecialStageState.Results;

        game.ClearBackgrounds();
        game.Deformation.ClearAll();
        game.Fade.PerformWhite(FadeDirection.In, 0);

        GuiResultsSpecial results = Room.Current.SpawnObject<GuiResultsSpecial>(_resultsSpecialPrefab, 0f, 0f);
        results.MessageEmerald = previousState >= SpecialStageState.Emerald;

        QueueRedraw();
        return true;
    }
}
