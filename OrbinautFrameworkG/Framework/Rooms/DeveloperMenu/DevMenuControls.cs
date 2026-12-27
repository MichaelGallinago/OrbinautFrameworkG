using Framework.Input;
using Framework.Localization;
using Framework.Save;
using Framework.Utilities;

namespace Framework.Rooms.DeveloperMenu;

/// <summary>
///     Handles state, navigation, cell popup actions, input capture, and softlock validation
///     for the developer menu controls submenu.
/// </summary>
public static class DevMenuControls
{
    public const int RowDevice = 0;
    public const int RowTableFirst = 1;
    public const int RowButtons = RowTableLast + 1;
    public const int BottomButtonCount = 3;
    private const int RowTableLast = RowTableFirst + InputFrame.ActionCount - 1;
    private const int TotalRows = RowButtons + 1;
    private const int PopupOptionCount = 3;

    public const int ButtonApply = 0;
    public const int ButtonCancel = 1;
    public const int ButtonDefault = 2;

    public const int PopupBind = 0;
    public const int PopupClear = 1;
    public const int PopupCancel = 2;

    private static readonly List<DevMenuControlsPage> Pages = [];

    private static DevMenu? _activeMenu;
    private static bool _subscribedToGamepads;

    public static DevMenuControlsMode Mode { get; private set; }
    public static int PageIndex { get; private set; }

    public static int Row { get; private set; } = RowTableFirst;

    public static int Column { get; private set; }

    public static int PopupOption { get; private set; }

    public static bool HighlightMissingDesktop { get; private set; }
    public static string StatusMessage { get; private set; } = string.Empty;
    public static bool StatusIsError { get; private set; }

    public static int ListeningSecondsLeft => DevMenuControlsCapture.ListeningSecondsLeft;

    public static IReadOnlyList<DevMenuControlsPage> CurrentPages => Pages;

    public static ControlBindingsProfile Draft { get; private set; } = new();

    /// <summary>
    ///     Opens the controls submenu with a fresh draft copy of <see cref="Settings.Controls" />.
    /// </summary>
    public static void Open(DevMenu menu)
    {
        _activeMenu = menu;
        Draft = Settings.Controls.Clone();
        Mode = DevMenuControlsMode.Navigate;
        PageIndex = 0;
        Row = RowTableFirst;
        Column = 0;
        PopupOption = PopupBind;
        DevMenuControlsCapture.Reset();
        HighlightMissingDesktop = false;
        StatusMessage = string.Empty;
        StatusIsError = false;

        RebuildPages();
        SubscribeGamepadEvents();
        if (Game.HasCurrent)
            Game.Current.Hotkeys.SuppressHotkeys = true;
    }

    /// <summary>
    ///     Closes the controls submenu and releases event subscriptions and hotkey suppression.
    /// </summary>
    public static void Close(Game? game = null)
    {
        Mode = DevMenuControlsMode.Navigate;
        DevMenuControlsCapture.Reset();
        _activeMenu = null;

        if (game is not null)
            game.Hotkeys.SuppressHotkeys = false;
        else if (Game.HasCurrent)
            Game.Current.Hotkeys.SuppressHotkeys = false;

        UnsubscribeGamepadEvents();
    }

    /// <summary>
    ///     Returns the editable <see cref="InputBindingTable" /> for the currently selected device page.
    /// </summary>
    public static InputBindingTable GetCurrentTable() =>
        DevMenuControlsPages.GetTable(Draft, Pages, PageIndex);

    /// <summary>
    ///     Processes one frame of controls menu interaction.
    /// </summary>
    public static void Update(DevMenu menu, Game game, InputFrame input)
    {
        if (Mode == DevMenuControlsMode.Listening)
        {
            UpdateListening(menu, game);
            return;
        }

        if (DevMenuControlsCapture.ConsumeCooldownTick()) return;

        if (Mode == DevMenuControlsMode.CellPopup)
        {
            UpdateCellPopup(menu, game, input);
            return;
        }

        UpdateNavigation(menu, game, input);
    }

    /// <summary>
    ///     Attempts to apply the current draft to <see cref="Settings.Controls" /> after softlock validation.
    /// </summary>
    public static bool TryApplyDraft(Game? game = null, bool saveToDisk = true)
    {
        if (!PlatformInfo.IsMobilePlatform && !Draft.HasRequiredDesktopBindings())
        {
            HighlightMissingDesktop = true;
            StatusMessage = Loc.DevMenuControls.ErrorMissingRequired;
            StatusIsError = true;
            return false;
        }

        Settings.Controls.CopyFrom(Draft);
        InputSystem.RefreshBindings();
        if (saveToDisk)
        {
            if (game is not null)
                game.SaveSettings();
            else
                SaveSystem.SaveSettings();
        }

        HighlightMissingDesktop = false;
        ClearStatus();
        return true;
    }

    private static void RebuildPages() =>
        PageIndex = DevMenuControlsPages.Rebuild(Pages, PageIndex);

    private static void ResetCurrentPageToDefault()
    {
        DevMenuControlsPages.ResetPageToDefault(Draft, Pages, PageIndex);

        if (!HighlightMissingDesktop || !Draft.HasRequiredDesktopBindings()) return;
        HighlightMissingDesktop = false;
        ClearStatus();
    }

    private static void UpdateNavigation(DevMenu menu, Game game, InputFrame input)
    {
        if (input.IsPressed(InputAction.Action2))
        {
            ExitToSettings(menu, game);
            return;
        }

        if (TryHandleRowMovement(menu, input)) return;
        if (TryHandleHorizontalMovement(menu, input)) return;

        if (!input.IsPressed(InputAction.Action1) && !input.IsPressed(InputAction.Start)) return;

        game.Input.ResetPressed(0);
        HandleConfirm(menu, game);
    }

    private static bool TryHandleRowMovement(DevMenu menu, InputFrame input)
    {
        if (input.IsPressed(InputAction.Down))
        {
            Row = (Row + 1) % TotalRows;
            menu.QueueRedraw();
            return true;
        }

        if (input.IsPressed(InputAction.Up))
        {
            Row = (Row - 1 + TotalRows) % TotalRows;
            menu.QueueRedraw();
            return true;
        }

        return false;
    }

    private static bool TryHandleHorizontalMovement(DevMenu menu, InputFrame input)
    {
        int delta = input.IsPressed(InputAction.Left) ? -1 : input.IsPressed(InputAction.Right) ? 1 : 0;
        if (delta == 0) return false;

        if (Row == RowDevice)
        {
            if (Pages.Count > 1)
            {
                PageIndex = (PageIndex + delta + Pages.Count) % Pages.Count;
                menu.QueueRedraw();
            }

            return true;
        }

        int columnCount = Row == RowButtons ? BottomButtonCount : InputBindingTable.SlotsPerAction;
        Column = (Column + delta + columnCount) % columnCount;
        menu.QueueRedraw();
        return true;
    }

    private static void HandleConfirm(DevMenu menu, Game game)
    {
        if (Row == RowDevice)
        {
            if (Pages.Count > 1)
            {
                PageIndex = (PageIndex + 1) % Pages.Count;
                menu.QueueRedraw();
            }

            return;
        }

        if (Row == RowButtons)
        {
            HandleBottomButton(menu, game);
            return;
        }

        Mode = DevMenuControlsMode.CellPopup;
        PopupOption = PopupBind;
        ClearStatus();
        menu.QueueRedraw();
    }

    private static void HandleBottomButton(DevMenu menu, Game game)
    {
        switch (Column)
        {
            case ButtonApply:
                if (TryApplyDraft(game))
                {
                    ExitToSettings(menu, game);
                }
                else
                {
                    game.Audio?.PlaySfx(menu.FailSound);
                    menu.QueueRedraw();
                }

                break;

            case ButtonCancel:
                ExitToSettings(menu, game);
                break;

            case ButtonDefault:
                ResetCurrentPageToDefault();
                game.Audio?.PlaySfx(menu.RingRightSound);
                menu.QueueRedraw();
                break;
        }
    }

    private static void UpdateCellPopup(DevMenu menu, Game game, InputFrame input)
    {
        if (input.IsPressed(InputAction.Action2))
        {
            Mode = DevMenuControlsMode.Navigate;
            menu.QueueRedraw();
            return;
        }

        if (input.IsPressed(InputAction.Left))
        {
            PopupOption = (PopupOption + PopupOptionCount - 1) % PopupOptionCount;
            menu.QueueRedraw();
            return;
        }

        if (input.IsPressed(InputAction.Right))
        {
            PopupOption = (PopupOption + 1) % PopupOptionCount;
            menu.QueueRedraw();
            return;
        }

        if (!input.IsPressed(InputAction.Action1) && !input.IsPressed(InputAction.Start)) return;

        game.Input.ResetPressed(0);
        ExecutePopupOption(menu, game);
    }

    private static void ExecutePopupOption(DevMenu menu, Game game)
    {
        switch (PopupOption)
        {
            case PopupBind:
                StartListening(menu, game);
                break;

            case PopupClear:
                var action = (InputAction)(Row - RowTableFirst);
                GetCurrentTable().Clear(action, Column);
                Mode = DevMenuControlsMode.Navigate;
                game.Audio?.PlaySfx(menu.RingRightSound);
                menu.QueueRedraw();
                break;

            default:
                Mode = DevMenuControlsMode.Navigate;
                menu.QueueRedraw();
                break;
        }
    }

    private static void StartListening(DevMenu menu, Game game)
    {
        if (Pages.Count == 0)
        {
            Mode = DevMenuControlsMode.Navigate;
            return;
        }

        DevMenuControlsPage page = Pages[PageIndex];
        if (page is { DeviceKind: DevMenuControlsDeviceKind.Gamepad, IsConnected: false })
        {
            Mode = DevMenuControlsMode.Navigate;
            StatusMessage = Loc.DevMenuControls.ErrorGamepadDisconnected;
            StatusIsError = true;
            game.Audio?.PlaySfx(menu.FailSound);
            menu.QueueRedraw();
            return;
        }

        Mode = DevMenuControlsMode.Listening;
        DevMenuControlsCapture.Start(page);
        ClearStatus();
        menu.QueueRedraw();
    }

    private static void UpdateListening(DevMenu menu, Game game)
    {
        bool armDelayWasActive = DevMenuControlsCapture.IsArmDelayActive;
        if (DevMenuControlsCapture.AdvanceListenTick(game.AdvanceBaseStep, out bool secondsChanged))
        {
            CancelListening(menu, game);
            return;
        }

        if (!armDelayWasActive && Pages.Count > 0)
        {
            if (DevMenuControlsCapture.PollBinding(Pages[PageIndex], out InputBinding captured, out bool cancelled))
            {
                ApplyCapturedBinding(menu, game, captured);
                return;
            }

            if (cancelled)
            {
                CancelListening(menu, game);
                return;
            }
        }

        if (secondsChanged)
            menu.QueueRedraw();
    }

    private static void ApplyCapturedBinding(DevMenu menu, Game game, InputBinding captured)
    {
        var action = (InputAction)(Row - RowTableFirst);
        GetCurrentTable().Set(action, Column, captured);

        if (HighlightMissingDesktop && Draft.HasRequiredDesktopBindings())
        {
            HighlightMissingDesktop = false;
            ClearStatus();
        }
        else
        {
            ClearStatus();
        }

        ExitListening();
        game.Input.ResetPressed(0);
        game.Audio?.PlaySfx(menu.RingRightSound);
        menu.QueueRedraw();
    }

    private static void CancelListening(DevMenu menu, Game game)
    {
        ExitListening();
        game.Input.ResetPressed(0);
        game.Audio?.PlaySfx(menu.FailSound);
        menu.QueueRedraw();
    }

    private static void ExitListening()
    {
        Mode = DevMenuControlsMode.Navigate;
        DevMenuControlsCapture.Stop();
    }

    private static void ExitToSettings(DevMenu menu, Game game)
    {
        Close(game);
        menu.LoadCategory(DevMenu.SettingsCategoryIndex);
        menu.QueueRedraw();
    }

    private static void ClearStatus()
    {
        StatusMessage = string.Empty;
        StatusIsError = false;
    }

    private static void SubscribeGamepadEvents()
    {
        if (_subscribedToGamepads) return;
        _subscribedToGamepads = true;
        InputSystem.GamepadConnectionChanged += OnGamepadConnectionChanged;
    }

    private static void UnsubscribeGamepadEvents()
    {
        if (!_subscribedToGamepads) return;
        _subscribedToGamepads = false;
        InputSystem.GamepadConnectionChanged -= OnGamepadConnectionChanged;
    }

    private static void OnGamepadConnectionChanged()
    {
        RebuildPages();
        if (Mode == DevMenuControlsMode.Listening && Pages.Count > 0 && !Pages[PageIndex].IsConnected)
        {
            Mode = DevMenuControlsMode.Navigate;
            DevMenuControlsCapture.Stop(false);
        }

        _activeMenu?.QueueRedraw();
    }
}
