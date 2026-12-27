using Framework.Background;
using Framework.Camera;
using Framework.Core;
using Framework.Fade;
using Framework.GameObjects;
using Framework.Input;
using Framework.Network;
using Framework.Player.Enums;
using Framework.Social;
using Godot;

namespace Framework.Rooms.LevelSelection;

[GameObject]
public sealed partial class LevelSelect : Node2D
{
    private const int SoundTestSlotCount = LevelSelectCatalog.HexEntryCount;
    private const int SoundTestFastStep = 16;
    private const int SoundTestJingleIndex = 8;
    private const int DownRepeatCooldown = 12;
    private const int PlayerChoiceCount = 5;
    private const int MaxEmeraldCount = 7;
    private const int CheatContinueCount = 14;
    private const int MaxCheatCodeLength = 16;
    private const int ByteMask = 0xFF;
    private const int FontSize = 7;
    private const float LineStepY = 8f;
    private const float TextBaselineOffsetY = 7f;
    private const float ColumnOffsetX = 152f;
    private const float PlayerIndexOffsetX = 88f;
    private const float ActLabelOffsetX = 120f;
    private const float LayoutStartOffsetX = 136f;
    private const float LayoutStartOffsetY = 87f;
    private const string BackgroundParallaxName = "BackgroundParallax";
    private const string CheatAllEmeralds = "04010206";
    private const string CheatExtraContinues = "01010204";
    private const string CheatDebugMode = "0200020400090007";

    private string _cheatCodeBuffer = string.Empty;
    private int _downCooldown;
    private int _lastDrawnPlayerIndex = int.MinValue;
    private int _lastDrawnSaveSlot = int.MinValue;
    private int _lastDrawnSelectedEntry = int.MinValue;
    private int _lastDrawnSoundIndex = int.MinValue;
    private Vector2 _lastDrawnViewSize = new(float.NaN, float.NaN);
    private bool _playerChoiceChanged;
    private int _selectedPlayerIndex;
    private int _selectedSoundIndex;

    [Export] private Parallax? _backgroundParallax;
    [Export] private AudioStream _bgmLevelSelect = null!;
    [Export] private AudioStream _bgmEmerald = null!;
    [Export] private AudioStream _continueSound = null!;
    [Export] private AudioStream _ringRightSound = null!;
    [Export] private AudioStream _ringLeftSound = null!;
    [Export] private AudioStream _warpEnterSound = null!;
    [Export] private AudioStream _failSound = null!;
    [Export] private AudioStream[] _soundTestStreams = [];
    [Export] private int _soundTestBgmCount;
    [Export] private Font _smallFont = null!;
    [Export] private LevelSelectEntry[] _stageEntries = [];

    public static string[] LevelEntries => LevelSelectCatalog.LevelEntries;

    public int SelectedEntry { get; set; }
    public string? RoomToLoad { get; private set; }
    public int SelectedIconFrame { get; private set; }
    private static int[] BackgroundPlaybackData => LevelSelectCatalog.BackgroundPlaybackData;

    public void EarlyUpdatePost()
    {
        Game game = Game.Current;

        if (_backgroundParallax is not null)
        {
            var frame = (int)MathF.Floor(game.FrameCounter * 0.5f);
            int frameIndex = BackgroundPlaybackData[frame % BackgroundPlaybackData.Length];
            _backgroundParallax.SetFrameIndex(frameIndex);
        }

        UpdateRedrawState(game);

        if (game.Fade.State != FadeState.None) return;

        InputFrame input = game.Input.Check(0);
        int direction = ReadVerticalDirection(game, input);

        if (direction != 0)
            NavigateVertical(direction);

        if (LevelEntries[SelectedEntry] == LevelSelectCatalog.SoundTestEntry)
            HandleSoundTestInput(game, input);
        else
            HandleNonSoundTestInput(game, input);
    }

    public override void _Ready()
    {
        Position = Vector2.Zero;

        Game game = Game.Current;
        game.AllowPause = false;
        _selectedPlayerIndex = game.Session is
            { PlayerMain: PlayerCharacter.Sonic, PlayerCpu: PlayerCharacter.Tails }
            ? 0
            : (int)game.Session.PlayerMain + 1;

        game.Audio?.PlayBgm(_bgmLevelSelect);
        game.Fade.PerformBlack(FadeDirection.In, 1);

        UpdateRoomToLoad();
        DiscordRpcSystem.SetLevelSelect();

        if (_backgroundParallax is not null) return;

        Node? roomRoot = Room.HasCurrent
            ? Room.Current
            : GetTree().CurrentScene ?? GetParent()?.GetParent();
        if (roomRoot is not null)
            _backgroundParallax = BackgroundRoot.Find(roomRoot)?.GetParallax(BackgroundParallaxName);
    }

    public override void _Draw()
    {
        View? view = Room.GetCurrentLocalView();
        float viewWidth = view?.Width ?? AspectRatio.ReferenceResolution.X;
        float viewHeight = view?.Height ?? AspectRatio.ReferenceResolution.Y;
        _lastDrawnViewSize = new Vector2(viewWidth, viewHeight);
        _lastDrawnSaveSlot = Game.Current.Session.CurrentSaveSlot;
        _lastDrawnSelectedEntry = SelectedEntry;
        _lastDrawnPlayerIndex = _selectedPlayerIndex;
        _lastDrawnSoundIndex = _selectedSoundIndex;

        float startX = viewWidth * 0.5f - LayoutStartOffsetX;
        float startY = viewHeight * 0.5f - LayoutStartOffsetY;
        float x = startX;
        float y = startY;

        int selectedEntryIndex = SelectedEntry;
        int previousEmptyIndex = selectedEntryIndex;
        do
        {
            previousEmptyIndex--;
        } while (previousEmptyIndex != -1 && LevelSelectCatalog.IsStringEntry(previousEmptyIndex));

        string[] mainNames = LevelSelectCatalog.EntryMainNames;
        string?[] actLabels = LevelSelectCatalog.EntryActLabels;
        for (var i = 0; i < mainNames.Length; i++)
        {
            string main = mainNames[i];

            switch (main)
            {
                case LevelSelectCatalog.PageBreakMarker:
                    x += ColumnOffsetX;
                    y = startY;
                    continue;
                case LevelSelectCatalog.PlayerMarker:
                {
                    if (CanChangePlayer(Game.Current))
                    {
                        Color playerColor = LevelEntries[selectedEntryIndex] != LevelSelectCatalog.SoundTestEntry
                            ? Colors.Yellow
                            : Colors.White;
                        string text = LevelSelectCatalog.HexStrings[_selectedPlayerIndex & ByteMask];
                        var position = new Vector2(x + PlayerIndexOffsetX, y + TextBaselineOffsetY);
                        DrawString(_smallFont, position, text, HorizontalAlignment.Left, -1, FontSize, playerColor);
                    }

                    y += LineStepY;
                    continue;
                }
            }

            if (main.Length > 0)
                DrawLevelEntry(main, actLabels[i], i, selectedEntryIndex, previousEmptyIndex, x, y);

            y += LineStepY;
        }
    }

    public void UpdateRoomToLoad()
    {
        RoomToLoad = null;
        SelectedIconFrame = 0;

        foreach (LevelSelectEntry entry in _stageEntries)
        {
            if (entry.EntryIndex != SelectedEntry) continue;

            RoomToLoad = string.IsNullOrEmpty(entry.ScenePath) ? null : entry.ScenePath;
            SelectedIconFrame = entry.IconFrame;
            break;
        }

        _downCooldown = 0;
    }

    private void UpdateRedrawState(Game game)
    {
        View? view = Room.GetCurrentLocalView();
        Vector2 viewSize = view is not null
            ? new Vector2(view.Width, view.Height)
            : AspectRatio.ReferenceResolution;
        if (viewSize != _lastDrawnViewSize ||
            game.Session.CurrentSaveSlot != _lastDrawnSaveSlot ||
            SelectedEntry != _lastDrawnSelectedEntry ||
            _selectedPlayerIndex != _lastDrawnPlayerIndex ||
            _selectedSoundIndex != _lastDrawnSoundIndex)
            QueueRedraw();
    }

    private int ReadVerticalDirection(Game game, InputFrame input)
    {
        if (game.AdvanceBaseStep && _downCooldown < DownRepeatCooldown)
            _downCooldown++;

        bool downUpdate = game.AdvanceBaseStep && _downCooldown >= DownRepeatCooldown;
        if (input.IsPressed(InputAction.Down) || (input.IsDown(InputAction.Down) && downUpdate))
            return 1;
        if (input.IsPressed(InputAction.Up) || (input.IsDown(InputAction.Up) && downUpdate))
            return -1;

        return 0;
    }

    private void NavigateVertical(int direction)
    {
        int total = LevelEntries.Length;
        do
        {
            SelectedEntry = (SelectedEntry + direction + total) % total;
        } while (!LevelSelectCatalog.IsStringEntry(SelectedEntry));

        UpdateRoomToLoad();
        QueueRedraw();
    }

    private void HandleNonSoundTestInput(Game game, InputFrame input)
    {
        if (input.IsPressed(InputAction.Left) || input.IsPressed(InputAction.Right))
        {
            HandlePageNavigation(input.IsPressed(InputAction.Left));
        }
        else if (input.IsPressed(InputAction.Action1) || input.IsPressed(InputAction.Start))
        {
            ConfirmSelection(game);
        }
        else if (input.IsPressed(InputAction.Action3) && CanChangePlayer(game))
        {
            _selectedPlayerIndex = (_selectedPlayerIndex + 1) % PlayerChoiceCount;
            _playerChoiceChanged = true;
            QueueRedraw();
        }
    }

    private void HandleSoundTestInput(Game game, InputFrame input)
    {
        if (input.IsPressed(InputAction.Start))
        {
            game.Audio?.StopBgm(1f);
            game.Fade.PerformBlack(FadeDirection.Out, 1, OnFadeLoadRoom);
        }
        else if (input.IsPressed(InputAction.Left))
        {
            _selectedSoundIndex = Math.Max(0, _selectedSoundIndex - 1);
            QueueRedraw();
        }
        else if (input.IsPressed(InputAction.Right))
        {
            _selectedSoundIndex = (_selectedSoundIndex + 1) % SoundTestSlotCount;
            QueueRedraw();
        }
        else if (input.IsPressed(InputAction.Action1))
        {
            _selectedSoundIndex = (_selectedSoundIndex + SoundTestFastStep) % SoundTestSlotCount;
            QueueRedraw();
        }
        else if (input.IsPressed(InputAction.Action3))
        {
            PlaySoundTestSound(game);
            QueueRedraw();
        }
    }

    private void PlaySoundTestSound(Game game)
    {
        PlaySelectedSound(game);
        ProcessSoundCheatCodes(game);
    }

    private void PlaySelectedSound(Game game)
    {
        if ((uint)_selectedSoundIndex >= (uint)_soundTestStreams.Length) return;

        AudioStream stream = _soundTestStreams[_selectedSoundIndex];

        if (_selectedSoundIndex < _soundTestBgmCount)
        {
            if (_selectedSoundIndex == SoundTestJingleIndex || ReferenceEquals(stream, game.Catalog.ExtraLifeBgm))
                game.Audio?.PlayJingle(stream);
            else
                game.Audio?.PlayBgm(stream);
        }
        else
        {
            game.Audio?.PlaySfx(stream);
        }
    }

    private void ProcessSoundCheatCodes(Game game)
    {
        if (_cheatCodeBuffer.Length >= MaxCheatCodeLength)
            _cheatCodeBuffer = _cheatCodeBuffer[2..];
        _cheatCodeBuffer += LevelSelectCatalog.HexStrings[_selectedSoundIndex & ByteMask];

        if (_cheatCodeBuffer.EndsWith(CheatAllEmeralds, StringComparison.Ordinal))
        {
            if (game.Session.EmeraldCount < MaxEmeraldCount)
            {
                game.Session.EmeraldCount = MaxEmeraldCount;
                game.Audio?.StopJingle();
                game.Audio?.StopBgm(0f);
                game.Audio?.PlayBgm(_bgmEmerald);
            }

            _cheatCodeBuffer = string.Empty;
        }
        else if (_cheatCodeBuffer.EndsWith(CheatExtraContinues, StringComparison.Ordinal))
        {
            if (game.Session.ContinueCount < CheatContinueCount)
            {
                game.Session.ContinueCount = CheatContinueCount;
                game.Audio?.PlaySfx(_continueSound);
            }

            _cheatCodeBuffer = string.Empty;
        }
        else if (_cheatCodeBuffer.EndsWith(CheatDebugMode, StringComparison.Ordinal))
        {
            if (!game.EnableDebugMode)
            {
                game.EnableDebugMode = true;
                game.Audio?.PlayRing(_ringRightSound, _ringLeftSound);
            }

            _cheatCodeBuffer = string.Empty;
        }
    }

    private void HandlePageNavigation(bool left)
    {
        int total = LevelEntries.Length;
        var previousPageLast = 0;
        var thisPageCurrent = 0;
        int currentIndex = SelectedEntry;

        for (int i = currentIndex; i >= 0; i--)
        {
            if (LevelEntries[i] == LevelSelectCatalog.PageBreakMarker)
            {
                thisPageCurrent = currentIndex - i - 1;
                previousPageLast = i - 1;
                break;
            }

            if (i != 0) continue;
            thisPageCurrent = currentIndex - i;
            previousPageLast = total - 1;
        }

        SelectedEntry = left
            ? FindPreviousPageEntry(previousPageLast, thisPageCurrent)
            : FindNextPageEntry(currentIndex, thisPageCurrent, total);

        UpdateRoomToLoad();
        QueueRedraw();
    }

    private static int FindPreviousPageEntry(int previousPageLast, int thisPageCurrent)
    {
        int previousPageFirst = previousPageLast;
        while (previousPageFirst > 0 && LevelEntries[previousPageFirst - 1] != LevelSelectCatalog.PageBreakMarker)
            previousPageFirst--;

        int newIndex = Math.Min(previousPageLast, previousPageFirst + thisPageCurrent);
        while (newIndex > 0 && !LevelSelectCatalog.IsStringEntry(newIndex)) newIndex--;

        return newIndex;
    }

    private static int FindNextPageEntry(int currentIndex, int thisPageCurrent, int total)
    {
        int nextPageFirst = currentIndex + 1;
        while (nextPageFirst != 0 && LevelEntries[nextPageFirst - 1] != LevelSelectCatalog.PageBreakMarker)
            nextPageFirst = (nextPageFirst + 1) % total;

        int nextPageLast = nextPageFirst;
        while (nextPageLast < total - 1 && LevelEntries[nextPageLast + 1] != LevelSelectCatalog.PageBreakMarker)
            nextPageLast++;

        int newIndex = Math.Min(nextPageFirst + thisPageCurrent, nextPageLast);
        while (!LevelSelectCatalog.IsStringEntry(newIndex)) newIndex--;

        return newIndex;
    }

    private void ConfirmSelection(Game game)
    {
        if (RoomToLoad is not null)
        {
            if (GameSceneNavigator.IsMatchingScenePath(RoomToLoad, game.Catalog.SpecialStageScene))
            {
                game.Audio?.PlaySfx(_warpEnterSound);

                game.Fade.PerformWhite(FadeDirection.Out, 1, OnFadeLoadRoom);
            }
            else
            {
                game.Fade.PerformBlack(FadeDirection.Out, 1, OnFadeLoadRoom);
            }

            game.Audio?.StopBgm(1f);
        }
        else
        {
            game.Audio?.PlaySfx(_failSound);
        }
    }

    private bool OnFadeLoadRoom()
    {
        Game game = Game.Current;

        if (game.Audio?.IsBgmPlaying() == true ||
            game.Audio?.IsSfxPlaying(_warpEnterSound) == true)
            return false;

        if (RoomToLoad is not null)
        {
            if (CanChangePlayer(game) && _playerChoiceChanged)
            {
                game.Session.PlayerMain =
                    _selectedPlayerIndex < 2 ? PlayerCharacter.Sonic : (PlayerCharacter)(_selectedPlayerIndex - 1);
                game.Session.PlayerCpu = _selectedPlayerIndex == 0 ? PlayerCharacter.Tails : PlayerCharacter.None;
            }

            game.ClearLevelDataAll();
            game.ChangeScene(RoomToLoad);
        }
        else
        {
            game.ChangeScene(game.Catalog.DevMenuScene);
        }

        return true;
    }

    private static bool CanChangePlayer(Game game) => game.Session.CurrentSaveSlot < 0 && !LanSession.IsActive;

    private void DrawLevelEntry(
        string main,
        string? actLabel,
        int entryIndex,
        int selectedEntryIndex,
        int previousEmptyIndex,
        float x,
        float y)
    {
        Color mainColor = entryIndex > previousEmptyIndex && entryIndex <= selectedEntryIndex
            ? Colors.Yellow
            : Colors.White;

        var mainPosition = new Vector2(x, y + TextBaselineOffsetY);
        if (main == LevelSelectCatalog.SoundTestEntry)
        {
            string soundText = LevelSelectCatalog.SoundTestStrings[_selectedSoundIndex & ByteMask];
            DrawString(_smallFont, mainPosition, soundText, HorizontalAlignment.Left, -1, FontSize, mainColor);
        }
        else
        {
            DrawString(_smallFont, mainPosition, main, HorizontalAlignment.Left, -1, FontSize, mainColor);
        }

        if (actLabel is null) return;
        Color actColor = entryIndex == selectedEntryIndex ? Colors.Yellow : Colors.White;
        var actPosition = new Vector2(x + ActLabelOffsetX, y + TextBaselineOffsetY);
        DrawString(_smallFont, actPosition, actLabel, HorizontalAlignment.Left, -1, FontSize, actColor);
    }
}
