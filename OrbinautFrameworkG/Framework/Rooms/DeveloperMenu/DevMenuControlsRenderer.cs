using System.Globalization;
using Framework.Input;
using Framework.Localization;
using Godot;

namespace Framework.Rooms.DeveloperMenu;

/// <summary>
///     Renders the minimalist controls configuration table, device header, cell action popup, and status footer.
/// </summary>
public static class DevMenuControlsRenderer
{
    private const float PanelWidth = 304f;
    private const float TitleOffsetY = 0f;
    private const float DeviceRowOffsetY = 14f;
    private const float StatusRowOffsetY = 24f;
    private const float HeaderRowOffsetY = 38f;
    private const float DividerOffsetY = 48f;
    private const float TableStartOffsetY = 52f;
    private const float TableRowStep = 13f;
    private const float ActionLabelOffsetX = 4f;
    private const float SlotStartOffsetX = 82f;
    private const float SlotWidth = 72f;
    private const float SlotStepX = 74f;
    private const float CellHeight = 11f;
    private const float ButtonsRowOffsetY = 168f;
    private const float FooterOffsetY = 190f;
    private const float PanelHeight = FooterOffsetY + DevMenu.FontSize;
    private const float PopupPaddingX = 6f;
    private const float PopupGapX = 10f;
    private const float PopupHeight = 15f;
    private const float PopupOffsetY = 2f;
    private const float ScreenMarginX = 4f;
    private const int MaxStatusChars = 36;
    private const string ListeningPlaceholder = "...";

    private static readonly Color ColorConnected = Colors.Green;
    private static readonly Color ColorDisconnected = Colors.Red;

    public static void Draw(DevMenu menu, float viewWidth, float viewHeight)
    {
        menu.DrawRect(new Rect2(0f, 0f, viewWidth, viewHeight), Colors.Black);
        float originY = MathF.Floor((viewHeight - PanelHeight) * 0.5f);
        menu.DrawCenteredText(Loc.DevMenuControls.Title, originY + TitleOffsetY, Colors.White);

        IReadOnlyList<DevMenuControlsPage> pages = DevMenuControls.CurrentPages;
        if (pages.Count == 0) return;

        DevMenuControlsPage page = pages[DevMenuControls.PageIndex];
        float originX = MathF.Floor((viewWidth - PanelWidth) * 0.5f);
        DrawDeviceHeader(menu, page, pages.Count, originY);
        DrawTableHeaders(menu, originX, originY);
        DrawBindingTable(menu, originX, originY, page);
        DrawBottomButtons(menu, originX, originY);
        DrawFooter(menu, originY);

        if (DevMenuControls.Mode == DevMenuControlsMode.CellPopup)
            DrawCellPopup(menu, originX, originY, viewWidth, viewHeight);
    }

    private static void DrawDeviceHeader(DevMenu menu, DevMenuControlsPage page, int pageCount, float originY)
    {
        bool deviceFocused = DevMenuControls.Row == DevMenuControls.RowDevice;
        Color headerColor = deviceFocused ? DevMenu.ColorSelected : DevMenu.ColorUnselected;

        string arrowsLeft = pageCount > 1 ? "< " : string.Empty;
        string arrowsRight = pageCount > 1 ? " >" : string.Empty;
        string pageCounter = pageCount > 1
            ? $" ({(DevMenuControls.PageIndex + 1).ToString(CultureInfo.InvariantCulture)}/" +
              $"{pageCount.ToString(CultureInfo.InvariantCulture)})"
            : string.Empty;

        var deviceLine = $"{arrowsLeft}{page.DisplayTitle}{arrowsRight}{pageCounter}";
        menu.DrawCenteredText(deviceLine, originY + DeviceRowOffsetY, headerColor);

        string statusText = page.IsConnected
            ? Loc.DevMenuControls.StatusConnected
            : Loc.DevMenuControls.StatusDisconnected;

        if (page is { DeviceKind: DevMenuControlsDeviceKind.Gamepad, IsConnected: true } &&
            !string.IsNullOrWhiteSpace(page.HardwareName))
        {
            var combined = $"{statusText} - {page.HardwareName.ToUpperInvariant()}";
            statusText = combined.Length <= MaxStatusChars ? combined : combined[..MaxStatusChars];
        }

        Color statusColor = page.IsConnected ? ColorConnected : ColorDisconnected;
        menu.DrawCenteredText(statusText, originY + StatusRowOffsetY, statusColor);
    }

    private static void DrawTableHeaders(DevMenu menu, float originX, float originY)
    {
        float headerY = originY + HeaderRowOffsetY;
        float dividerY = originY + DividerOffsetY;

        DrawLeftString(menu, Loc.DevMenuControls.HeaderAction, originX + ActionLabelOffsetX, headerY,
            DevMenu.ColorUnselected);

        DrawCenteredInRect(menu, Loc.DevMenuControls.HeaderSlot1, originX + SlotStartOffsetX, headerY, SlotWidth,
            DevMenu.ColorUnselected);
        DrawCenteredInRect(menu, Loc.DevMenuControls.HeaderSlot2, originX + SlotStartOffsetX + SlotStepX, headerY,
            SlotWidth, DevMenu.ColorUnselected);
        DrawCenteredInRect(menu, Loc.DevMenuControls.HeaderSlot3, originX + SlotStartOffsetX + SlotStepX * 2f,
            headerY, SlotWidth, DevMenu.ColorUnselected);

        menu.DrawLine(
            new Vector2(originX + ActionLabelOffsetX, dividerY),
            new Vector2(originX + PanelWidth - ActionLabelOffsetX, dividerY),
            DevMenu.ColorUnselected);
    }

    private static void DrawBindingTable(DevMenu menu, float originX, float originY, DevMenuControlsPage page)
    {
        InputBindingTable table = DevMenuControls.GetCurrentTable();
        bool showMissingError = DevMenuControls.HighlightMissingDesktop &&
                                page.DeviceKind is DevMenuControlsDeviceKind.Keyboard
                                    or DevMenuControlsDeviceKind.Mouse;

        for (var i = 0; i < InputFrame.ActionCount; i++)
        {
            var action = (InputAction)i;
            int tableRow = DevMenuControls.RowTableFirst + i;
            float rowY = originY + TableStartOffsetY + i * TableRowStep;
            bool rowSelected = DevMenuControls.Row == tableRow;

            bool missingAction = showMissingError && DevMenuControls.Draft.IsActionMissingOnDesktop(action);
            Color actionColor = missingAction
                ? Colors.Red
                : rowSelected
                    ? DevMenu.ColorSelected
                    : DevMenu.ColorUnselected;

            DrawLeftString(menu, GetActionLabel(action), originX + ActionLabelOffsetX, rowY,
                actionColor);

            for (var slot = 0; slot < InputBindingTable.SlotsPerAction; slot++)
            {
                float slotX = originX + SlotStartOffsetX + slot * SlotStepX;
                bool cellSelected = rowSelected && DevMenuControls.Column == slot;
                bool listeningHere = cellSelected && DevMenuControls.Mode == DevMenuControlsMode.Listening;

                if (cellSelected)
                    menu.DrawRect(new Rect2(slotX, rowY - 1f, SlotWidth, CellHeight), Colors.White, false, 1f);

                string cellText = listeningHere
                    ? ListeningPlaceholder
                    : table.Get(action, slot).FormatDisplayName();

                Color textColor = cellSelected ? DevMenu.ColorSelected : DevMenu.ColorUnselected;
                DrawCenteredInRect(menu, cellText, slotX, rowY, SlotWidth, textColor);
            }
        }
    }

    private static void DrawBottomButtons(DevMenu menu, float originX, float originY)
    {
        bool rowSelected = DevMenuControls.Row == DevMenuControls.RowButtons;
        float buttonWidth = MathF.Floor(PanelWidth / DevMenuControls.BottomButtonCount);
        float buttonsY = originY + ButtonsRowOffsetY;

        DrawBottomButton(menu, Loc.DevMenuControls.Apply, originX, buttonsY, buttonWidth,
            rowSelected && DevMenuControls.Column == DevMenuControls.ButtonApply);
        DrawBottomButton(menu, Loc.DevMenuControls.Cancel, originX + buttonWidth, buttonsY, buttonWidth,
            rowSelected && DevMenuControls.Column == DevMenuControls.ButtonCancel);
        DrawBottomButton(menu, Loc.DevMenuControls.Default, originX + buttonWidth * 2f, buttonsY, buttonWidth,
            rowSelected && DevMenuControls.Column == DevMenuControls.ButtonDefault);
    }

    private static void DrawBottomButton(
        DevMenu menu,
        string label,
        float x,
        float buttonsY,
        float width,
        bool selected)
    {
        Color color = selected ? DevMenu.ColorSelected : DevMenu.ColorUnselected;
        if (selected)
        {
            var rect = new Rect2(x + 8f, buttonsY - 2f, width - 16f, CellHeight + 2f);
            menu.DrawRect(rect, Colors.White, false, 1f);
        }

        DrawCenteredInRect(menu, label, x, buttonsY, width, color);
    }

    private static void DrawFooter(DevMenu menu, float originY)
    {
        float footerY = originY + FooterOffsetY;
        if (DevMenuControls.Mode == DevMenuControlsMode.Listening)
        {
            var prompt = string.Format(
                CultureInfo.InvariantCulture,
                Loc.DevMenuControls.ListeningPromptFormat,
                DevMenuControls.ListeningSecondsLeft);
            menu.DrawCenteredText(prompt, footerY, Colors.White);
            return;
        }

        if (string.IsNullOrEmpty(DevMenuControls.StatusMessage)) return;

        Color color = DevMenuControls.StatusIsError ? Colors.Red : Colors.White;
        menu.DrawCenteredText(DevMenuControls.StatusMessage, footerY, color);
    }

    private static void DrawCellPopup(DevMenu menu, float originX, float originY, float viewWidth, float viewHeight)
    {
        string bindLabel = Loc.DevMenuControls.PopupBind;
        string clearLabel = Loc.DevMenuControls.PopupClear;
        string cancelLabel = Loc.DevMenuControls.PopupCancel;

        Font font = menu.SystemFont;
        float bindWidth = font.GetStringSize(bindLabel, fontSize: DevMenu.FontSize).X;
        float clearWidth = font.GetStringSize(clearLabel, fontSize: DevMenu.FontSize).X;
        float cancelWidth = font.GetStringSize(cancelLabel, fontSize: DevMenu.FontSize).X;

        float popupWidth = PopupPaddingX * 2f + bindWidth + clearWidth + cancelWidth + PopupGapX * 2f;

        int actionRow = DevMenuControls.Row - DevMenuControls.RowTableFirst;
        float cellX = originX + SlotStartOffsetX + DevMenuControls.Column * SlotStepX;
        float cellY = originY + TableStartOffsetY + actionRow * TableRowStep;

        float popupX = MathF.Floor(cellX + (SlotWidth - popupWidth) * 0.5f);
        popupX = Math.Clamp(popupX, ScreenMarginX, MathF.Max(ScreenMarginX, viewWidth - popupWidth - ScreenMarginX));

        float popupY = cellY + CellHeight + PopupOffsetY;
        if (popupY + PopupHeight > viewHeight - ScreenMarginX)
            popupY = cellY - PopupHeight - PopupOffsetY;

        var popupRect = new Rect2(popupX, popupY, popupWidth, PopupHeight);
        menu.DrawRect(popupRect, Colors.Black);
        menu.DrawRect(popupRect, Colors.White, false, 1f);

        float textY = popupY + 3f;
        float cursorX = popupX + PopupPaddingX;
        DrawLeftString(menu, bindLabel, cursorX, textY, GetPopupItemColor(DevMenuControls.PopupBind));

        cursorX += bindWidth + PopupGapX;
        DrawLeftString(menu, clearLabel, cursorX, textY, GetPopupItemColor(DevMenuControls.PopupClear));

        cursorX += clearWidth + PopupGapX;
        DrawLeftString(menu, cancelLabel, cursorX, textY, GetPopupItemColor(DevMenuControls.PopupCancel));
    }

    private static string GetActionLabel(InputAction action) => action switch
    {
        InputAction.Up => Loc.DevMenuControls.ActionUp,
        InputAction.Down => Loc.DevMenuControls.ActionDown,
        InputAction.Left => Loc.DevMenuControls.ActionLeft,
        InputAction.Right => Loc.DevMenuControls.ActionRight,
        InputAction.Action1 => Loc.DevMenuControls.Action1,
        InputAction.Action2 => Loc.DevMenuControls.Action2,
        InputAction.Action3 => Loc.DevMenuControls.Action3,
        InputAction.Start => Loc.DevMenuControls.ActionStart,
        _ => string.Empty
    };

    private static Color GetPopupItemColor(int optionIndex) =>
        DevMenuControls.PopupOption == optionIndex ? DevMenu.ColorSelected : DevMenu.ColorUnselected;

    private static void DrawLeftString(DevMenu menu, string text, float x, float topY, Color color) =>
        menu.DrawString(
            menu.SystemFont,
            new Vector2(x, topY + DevMenu.FontSize),
            text,
            HorizontalAlignment.Left,
            -1,
            DevMenu.FontSize,
            color);

    private static void DrawCenteredInRect(DevMenu menu, string text, float x, float topY, float width, Color color)
    {
        float textWidth = menu.SystemFont.GetStringSize(text, fontSize: DevMenu.FontSize).X;
        float drawX = MathF.Floor(x + (width - textWidth) * 0.5f);
        DrawLeftString(menu, text, drawX, topY, color);
    }
}
