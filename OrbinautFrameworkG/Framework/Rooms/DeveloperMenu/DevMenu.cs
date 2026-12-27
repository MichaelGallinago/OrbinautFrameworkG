using System.Globalization;
using Framework.Camera;
using Framework.Core;
using Framework.GameObjects;
using Framework.Input;
using Framework.Localization;
using Framework.Network;
using Framework.Rooms.StageDirectors;
using Framework.Save;
using Framework.Social;
using Framework.Utilities;
using Framework.Window;
using Godot;

namespace Framework.Rooms.DeveloperMenu;

[GameObject]
public sealed partial class DevMenu : Node2D
{
    public const int MainMenuCategoryIndex = 0;
    public const int StartGameCategoryIndex = 1;
    public const int RoomSelectCategoryIndex = 2;
    public const int SettingsCategoryIndex = 3;
    public const int Player1CategoryIndex = 4;
    public const int Player2CategoryIndex = 5;
    public const int LanCategoryIndex = 6;
    public const int ControlsCategoryIndex = 7;
    public const int FontSize = 8;
    private const int NetworkCoOpMainMenuOption = 3;
    private const int SteamEndpointOptionIndex = 4;
    private const int OptionsPerPage = 7;
    private const float LineHeight = 8f;
    private const float CenterOffsetY = 16f;
    private const float TitleOffsetY = -48f;
    private const float PageCounterOffsetY = -16f;
    private const string ConnectLobbyArgument = "+connect_lobby";

    public static readonly Color ColorSelected = Colors.White;
    public static readonly Color ColorUnselected = new("6D6D6D");

    private List<MenuCategory> _categories = [];

    [Export] private AudioStream _failSound = null!;
    [Export] private AudioStream _actClearBgm = null!;
    [Export] private AudioStream _ringRightSound = null!;
    [Export] private AudioStream _ringLeftSound = null!;
    [Export] private Font _systemFont = null!;
    [Export] private Texture2D _hudAtlas = null!;
    [Export] private Texture2D _ringTexture = null!;

    [Export(PropertyHint.File, "*.tscn")] private string[] _roomScenes = [];
    [Export(PropertyHint.File, "*.tscn")] private string _defaultStageScene = string.Empty;
    [Export(PropertyHint.File, "*.tscn")] private string _ghzNextStageScene = string.Empty;
    [Export(PropertyHint.File, "*.tscn")] private string _clearStageScene = string.Empty;

    public static int InitialCategoryId { get; set; }

    public int CategoryId { get; private set; }
    public int OptionId { get; set; }
    public string RoomToLoad { get; set; } = string.Empty;
    public AudioStream FailSound => _failSound;
    public AudioStream RingRightSound => _ringRightSound;
    public Font SystemFont => _systemFont;
    public string DefaultStageScene => _defaultStageScene;

    private AudioStream ActClearBgm => _actClearBgm;
    private AudioStream RingLeftSound => _ringLeftSound;

    public void EarlyUpdatePost()
    {
        Game game = Game.Current;
        if (game.State != GameState.Normal) return;

        InputFrame input = game.Input.CheckMenu(0);
        if (CategoryId == ControlsCategoryIndex)
        {
            DevMenuControls.Update(this, game, input);
            return;
        }

        if (CategoryId == LanCategoryIndex && DevMenuLan.IsEditingAddress)
        {
            DevMenuLan.Update(this, game, input);
            return;
        }

        HandleVerticalNavigation(input);

        if (TryDeleteSaveSlot(input))
            return;

        if (input.IsPressed(InputAction.Action2))
        {
            HandleBackAction(game);
            return;
        }

        switch (CategoryId)
        {
            case SettingsCategoryIndex:
                HandleSettingsInputIfPressed(game, input);
                return;
            case LanCategoryIndex:
                DevMenuLan.Update(this, game, input);
                return;
        }

        if (!input.IsPressed(InputAction.Action1) && !input.IsPressed(InputAction.Start)) return;

        game.Input.ResetPressed(0);
        DevMenuActions.HandleSelection(this, game);
        QueueRedraw();
    }

    public override void _Ready()
    {
        Position = Vector2.Zero;

        Game game = Game.Current;
        game.AllowPause = false;
        game.Fade.Cancel();

        _categories = DevMenuCategoryFactory.CreateCategories();
        int initialCategory = InitialCategoryId;
        InitialCategoryId = 0;
        if (!PlatformInfo.SupportsNetworkCoOp && initialCategory == LanCategoryIndex)
            initialCategory = MainMenuCategoryIndex;
        LoadCategory(initialCategory);
        if (initialCategory == LanCategoryIndex)
            _categories[MainMenuCategoryIndex].SavedOptionId = NetworkCoOpMainMenuOption;
        WindowManager.ResolutionChanged += OnResolutionChanged;
        DiscordRpcSystem.SetMenu();

        CheckCmdlineLobbyConnect();
    }

    public override void _ExitTree()
    {
        WindowManager.ResolutionChanged -= OnResolutionChanged;

        if (CategoryId == ControlsCategoryIndex)
            DevMenuControls.Close(Game.HasCurrent ? Game.Current : null);

        if (LanSession.State != LanState.InGame)
            DevMenuLan.Stop();

        ExitTreeCore();
    }

    public override void _Draw()
    {
        View? view = Room.GetCurrentLocalView();
        float viewWidth = view?.Width ?? AspectRatio.ReferenceResolution.X;
        float viewHeight = view?.Height ?? AspectRatio.ReferenceResolution.Y;

        if (CategoryId == ControlsCategoryIndex)
        {
            DevMenuControlsRenderer.Draw(this, viewWidth, viewHeight);
            return;
        }

        if (CategoryId == LanCategoryIndex && DevMenuLan.IsEditingAddress)
        {
            DevMenuLan.DrawAddressEditor(this, viewWidth, viewHeight);
            return;
        }

        MenuCategory category = _categories[CategoryId];
        int count = category.Entries.Count;
        int pageIndex = OptionId / OptionsPerPage;
        int totalPages = (count + OptionsPerPage - 1) / OptionsPerPage;
        int first = pageIndex * OptionsPerPage;
        int last = Math.Min(count, first + OptionsPerPage);

        float menuTopY = viewHeight * 0.5f - CenterOffsetY;

        DrawRect(new Rect2(0f, 0f, viewWidth, viewHeight), Colors.Black);
        DrawCenteredText(GetCategoryTitle(category), menuTopY + TitleOffsetY, Colors.White, viewWidth);

        if (totalPages > 1)
        {
            var pageText = $"({pageIndex + 1}/{totalPages})";
            DrawCenteredText(pageText, menuTopY + PageCounterOffsetY, ColorUnselected, viewWidth);
        }

        DrawCategoryOptions(category, menuTopY, first, last, viewWidth);

        if (CategoryId == LanCategoryIndex)
            DevMenuLanRenderer.DrawLanSlots(this, _hudAtlas, _ringTexture, viewWidth, menuTopY);
    }

    public string GetRoomScenePath(int index) =>
        (uint)index < (uint)_roomScenes.Length ? _roomScenes[index] : Game.Current.Catalog.DevMenuScene;

    public string GetNextRoomForProgress(int gameProgressFlag) => gameProgressFlag switch
    {
        StageDirectorGhz.GameProgressGhz => _ghzNextStageScene,
        SaveData.GameProgressMax => _clearStageScene,
        _ => _defaultStageScene
    };

    public IReadOnlyList<string> GetCategoryEntries(int categoryId) =>
        categoryId >= 0 && categoryId < _categories.Count ? _categories[categoryId].Entries : [];

    public IList<string> GetCategoryMutableEntries(int categoryId) =>
        categoryId >= 0 && categoryId < _categories.Count ? _categories[categoryId].Entries : [];

    public void LoadCategory(int newId)
    {
        if (newId < 0 || newId >= _categories.Count) return;
        if (newId == LanCategoryIndex && !PlatformInfo.SupportsNetworkCoOp) return;

        if (CategoryId == ControlsCategoryIndex && newId != ControlsCategoryIndex)
            DevMenuControls.Close(Game.HasCurrent ? Game.Current : null);

        if (CategoryId == LanCategoryIndex && newId != LanCategoryIndex && LanSession.State != LanState.InGame)
            DevMenuLan.Stop();

        MenuCategory current = _categories[CategoryId];
        MenuCategory target = _categories[newId];

        if (newId == current.ParentId)
        {
            current.SavedOptionId = 0;
        }
        else
        {
            target.ParentId = CategoryId;
            target.SavedOptionId = 0;
            current.SavedOptionId = OptionId;
        }

        CategoryId = newId;
        OptionId = target.SavedOptionId;

        if (CategoryId == SettingsCategoryIndex)
        {
            RefreshSettingsEntries();
            OptionId = Math.Clamp(OptionId, 0, Math.Max(0, target.Entries.Count - 1));
        }

        if (CategoryId == ControlsCategoryIndex)
        {
            DevMenuControls.Open(this);
            return;
        }

        if (CategoryId != LanCategoryIndex) return;

        OptionId = 0;
        target.SavedOptionId = 0;
        DevMenuLan.Initialize(_categories[LanCategoryIndex].Entries);
    }

    public void HandleSettingsInput(Game game, bool left, bool right) => DevMenuSettings.HandleInput(
        this, game, OptionId, left, right, ActClearBgm, RingRightSound, RingLeftSound);

    public void DrawCenteredText(string text, float startY, Color color)
    {
        View? view = Room.GetCurrentLocalView();
        float viewWidth = view?.Width ?? AspectRatio.ReferenceResolution.X;
        DrawCenteredText(text, startY, color, viewWidth);
    }

    private void OnResolutionChanged()
    {
        if (!IsInstanceValid(this) || IsQueuedForDeletion())
        {
            WindowManager.ResolutionChanged -= OnResolutionChanged;
            return;
        }

        if (_categories.Count > SettingsCategoryIndex)
            DevMenuSettings.RefreshEntries(_categories[SettingsCategoryIndex].Entries);

        QueueRedraw();
    }

    private void CheckCmdlineLobbyConnect()
    {
        if (!PlatformInfo.SupportsSteamCoOp) return;

        string[] args = OS.GetCmdlineArgs();
        for (var i = 0; i < args.Length; i++)
        {
            if (!args[i].Equals(ConnectLobbyArgument, StringComparison.OrdinalIgnoreCase)) continue;
            if (i + 1 >= args.Length) continue;
            if (!ulong.TryParse(args[i + 1], out ulong lobbyId) || lobbyId == 0) continue;

            LoadCategory(LanCategoryIndex);
            SteamTransport.JoinLobby(lobbyId);
            break;
        }
    }

    private void HandleVerticalNavigation(InputFrame input)
    {
        int optionsCount = _categories[CategoryId].Entries.Count;
        if (optionsCount <= 0) return;

        if (input.IsPressed(InputAction.Down))
            MoveOption(1, optionsCount);
        else if (input.IsPressed(InputAction.Up))
            MoveOption(-1, optionsCount);
    }

    private void MoveOption(int delta, int optionsCount)
    {
        OptionId = (OptionId + delta + optionsCount) % optionsCount;
        if (CategoryId == LanCategoryIndex &&
            LanSession.Mode == NetworkMode.Steam &&
            OptionId == SteamEndpointOptionIndex)
            OptionId = (OptionId + delta + optionsCount) % optionsCount;
        QueueRedraw();
    }

    private bool TryDeleteSaveSlot(InputFrame input)
    {
        if (!input.IsPressed(InputAction.Action3) || CategoryId != StartGameCategoryIndex || OptionId <= 0)
            return false;

        int slot = OptionId - 1;
        _categories[StartGameCategoryIndex].Entries[OptionId] =
            string.Format(CultureInfo.InvariantCulture, Loc.DevMenu.SaveSlot, slot);
        SaveSystem.DeleteData(slot);
        QueueRedraw();
        return true;
    }

    private void HandleBackAction(Game game)
    {
        switch (CategoryId)
        {
            case SettingsCategoryIndex: game.SaveSettings(); break;
            case LanCategoryIndex: DevMenuLan.Stop(); break;
        }

        LoadCategory(_categories[CategoryId].ParentId);
        QueueRedraw();
    }

    private void HandleSettingsInputIfPressed(Game game, InputFrame input)
    {
        if (DevMenuSettings.IsControlsOption(OptionId) &&
            (input.IsPressed(InputAction.Action1) || input.IsPressed(InputAction.Start)))
        {
            game.Input.ResetPressed(0);
            LoadCategory(ControlsCategoryIndex);
            QueueRedraw();
            return;
        }

        bool pressLeft = input.IsPressed(InputAction.Left);
        bool pressRight = input.IsPressed(InputAction.Right);
        if (!pressLeft && !pressRight) return;
        HandleSettingsInput(game, pressLeft, pressRight);
        QueueRedraw();
    }

    private void RefreshSettingsEntries() =>
        DevMenuSettings.RefreshEntries(_categories[SettingsCategoryIndex].Entries);

    private string GetCategoryTitle(MenuCategory category)
    {
        if (CategoryId is not (Player1CategoryIndex or Player2CategoryIndex))
            return category.Title;

        var slotHeader = string.Format(
            CultureInfo.InvariantCulture,
            Loc.DevMenu.SaveSlotHeader,
            Game.Current.Session.CurrentSaveSlot);
        return $"{category.Title}\n{slotHeader}";
    }

    private void DrawCategoryOptions(MenuCategory category, float menuTopY, int first, int last, float viewWidth)
    {
        for (int i = first; i < last; i++)
        {
            float optionY = menuTopY + i % OptionsPerPage * LineHeight;
            Color textColor = i == OptionId ? ColorSelected : ColorUnselected;
            DrawCenteredText(category.Entries[i], optionY, textColor, viewWidth);
        }
    }

    private void DrawCenteredText(string text, float startY, Color color, float viewWidth)
    {
        if (!text.Contains('\n'))
        {
            DrawCenteredLine(text.TrimEnd('\r'), startY, color, viewWidth);
            return;
        }

        ReadOnlySpan<char> remaining = text.AsSpan();
        var lineIndex = 0;
        while (true)
        {
            int newlineIndex = remaining.IndexOf('\n');
            ReadOnlySpan<char> line = newlineIndex >= 0 ? remaining[..newlineIndex] : remaining;
            line = line.TrimEnd('\r');
            DrawCenteredLine(line.ToString(), startY + lineIndex * LineHeight, color, viewWidth);
            if (newlineIndex < 0) break;

            remaining = remaining[(newlineIndex + 1)..];
            lineIndex++;
        }
    }

    private void DrawCenteredLine(string line, float lineY, Color color, float viewWidth)
    {
        float textWidth = SystemFont.GetStringSize(line, fontSize: FontSize).X;
        float x = MathF.Floor((viewWidth - textWidth) * 0.5f);
        DrawString(
            SystemFont,
            new Vector2(x, lineY + LineHeight),
            line,
            HorizontalAlignment.Left,
            -1,
            FontSize,
            color);
    }
}
