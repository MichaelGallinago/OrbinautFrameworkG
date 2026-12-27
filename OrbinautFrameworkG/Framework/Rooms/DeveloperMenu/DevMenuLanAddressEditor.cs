using System.Globalization;
using System.Net;
using System.Net.Sockets;
using Framework.Input;
using Framework.Localization;
using Framework.Utilities;
using Godot;

namespace Framework.Rooms.DeveloperMenu;

/// <summary>
///     Handles visual editing, digit manipulation, and clipboard pasting of target network addresses.
/// </summary>
public static class DevMenuLanAddressEditor
{
    private const int DigitCount = 17;
    private const int OctetCount = 4;
    private const int DigitsPerOctet = 3;
    private const int IpDigitCount = OctetCount * DigitsPerOctet;
    private const int FirstOctetEnd = 3;
    private const int SecondOctetEnd = 6;
    private const int ThirdOctetEnd = 9;
    private const int PortTextOffset = 6;
    private const int MaxDigit = 9;
    private const int DecimalBase = 10;
    private const int HundredsPlace = 100;
    private const int ThousandsPlace = 1000;
    private const int TenThousandsPlace = 10000;
    private const int BackspaceBit = 10;
    private const int SeparatorBit = 11;
    private const int MaxOctetValue = 255;
    private const int MinPort = 1;
    private const int MaxPort = 65535;
    private const int FontSize = 8;
    private const float DisplayY = 112f;
    private const float HeaderY = 24f;
    private const float ResolvedOffsetY = 36f;
    private const float CursorBaseOffsetY = 8f;
    private const float CursorTopOffsetY = -1f;
    private const float CursorBottomOffsetY = 17f;
    private const string CursorUpSymbol = "^";
    private const string CursorDownSymbol = "v";

    private static readonly string[] DigitStrings = ["0", "1", "2", "3", "4", "5", "6", "7", "8", "9"];
    private static readonly byte[] EditDigits = new byte[DigitCount];

    private static int _cursorIndex;
    private static ushort _previousKeyBits;

    public static bool IsEditing { get; private set; }

    public static void StartEditing(string targetIp, int targetPort)
    {
        IsEditing = true;
        _cursorIndex = 0;
        _previousKeyBits = GetDigitKeyBits();
        SetDigitsFromAddress(targetIp, targetPort);
    }

    public static void StopEditing()
    {
        IsEditing = false;
        _previousKeyBits = 0;
    }

    public static void SetDigitsFromAddress(string ip, int port)
    {
        if (IPAddress.TryParse(ip, out IPAddress? address) &&
            address.AddressFamily == AddressFamily.InterNetwork)
        {
            Span<byte> bytes = stackalloc byte[OctetCount];
            if (address.TryWriteBytes(bytes, out _))
                for (var i = 0; i < OctetCount; i++)
                {
                    byte octetByte = bytes[i];
                    EditDigits[i * DigitsPerOctet] = (byte)(octetByte / HundredsPlace);
                    EditDigits[i * DigitsPerOctet + 1] = (byte)(octetByte / DecimalBase % DecimalBase);
                    EditDigits[i * DigitsPerOctet + 2] = (byte)(octetByte % DecimalBase);
                }
        }

        int clampedPort = Math.Clamp(port, MinPort, MaxPort);
        EditDigits[IpDigitCount] = (byte)(clampedPort / TenThousandsPlace % DecimalBase);
        EditDigits[IpDigitCount + 1] = (byte)(clampedPort / ThousandsPlace % DecimalBase);
        EditDigits[IpDigitCount + 2] = (byte)(clampedPort / HundredsPlace % DecimalBase);
        EditDigits[IpDigitCount + 3] = (byte)(clampedPort / DecimalBase % DecimalBase);
        EditDigits[IpDigitCount + 4] = (byte)(clampedPort % DecimalBase);
    }

    public static void UpdateInput(
        DevMenu menu,
        Game game,
        InputFrame input,
        Action<string, int> onAddressConfirmed,
        Action<DevMenuLanEndpoint> onEndpointPasted)
    {
        ushort currentBits = GetDigitKeyBits();
        var justPressed = (ushort)(currentBits & ~_previousKeyBits);
        _previousKeyBits = currentBits;

        if (TryHandleDirectDigitKeys(menu, justPressed)) return;
        if (TryHandleSeparatorOrBackspace(menu, justPressed)) return;
        if (TryHandleNavigation(menu, input)) return;
        TryHandleActions(menu, game, input, onAddressConfirmed, onEndpointPasted);
    }

    public static void PasteFromClipboard(DevMenu menu, Game game, Action<DevMenuLanEndpoint> onEndpointPasted)
    {
        string text = string.Empty;
        try
        {
            if (!DisplayServerUtils.IsHeadless)
                text = DisplayServer.ClipboardGet();
        }
        catch (Exception exception)
        {
            GD.PushWarning($"[DevMenuLan] Clipboard read failed: {exception}");
            text = string.Empty;
        }

        if (DevMenuLanEndpoint.TryParse(text, out DevMenuLanEndpoint endpoint))
        {
            if (!endpoint.IsAutoLan)
                SetDigitsFromAddress(endpoint.Ip, endpoint.Port);

            onEndpointPasted(endpoint);
            game.Audio?.PlaySfx(menu.RingRightSound);
            menu.QueueRedraw();
            return;
        }

        game.Audio?.PlaySfx(menu.FailSound);
        menu.QueueRedraw();
    }

    public static void DrawAddressEditor(DevMenu menu, float viewWidth, float viewHeight)
    {
        menu.DrawRect(new Rect2(0f, 0f, viewWidth, viewHeight), Colors.Black);
        menu.DrawCenteredText(
            $"{Loc.DevMenuLan.AddressEditorTitle}\n{Loc.DevMenuLan.AddressEditorHint}",
            HeaderY,
            Colors.White);

        ReadValues(out int octet0, out int octet1, out int octet2, out int octet3, out int port, out bool isValid);

        var formatted = string.Create(DigitCount + PortTextOffset, EditDigits, WriteFormattedAddress);
        float formattedWidth = menu.SystemFont.GetStringSize(formatted, fontSize: FontSize).X;
        float startX = MathF.Floor((viewWidth - formattedWidth) * 0.5f);

        menu.DrawCenteredText(formatted, DisplayY, DevMenu.ColorUnselected);
        DrawCursor(menu, startX, formatted);

        var resolved = string.Format(
            CultureInfo.InvariantCulture,
            Loc.DevMenuLan.ResolvedFormat,
            octet0,
            octet1,
            octet2,
            octet3,
            port);
        menu.DrawCenteredText(resolved, DisplayY + ResolvedOffsetY, isValid ? Colors.Green : Colors.Red);
    }

    private static ushort GetDigitKeyBits()
    {
        ushort bits = 0;
        for (var digit = 0; digit <= MaxDigit; digit++)
            if (Godot.Input.IsKeyPressed((Key)((int)Key.Key0 + digit)) ||
                Godot.Input.IsKeyPressed((Key)((int)Key.Kp0 + digit)))
                bits |= (ushort)(1 << digit);

        if (Godot.Input.IsKeyPressed(Key.Backspace))
            bits |= 1 << BackspaceBit;

        if (Godot.Input.IsKeyPressed(Key.Period) ||
            Godot.Input.IsKeyPressed(Key.KpPeriod) ||
            Godot.Input.IsKeyPressed(Key.Colon))
            bits |= 1 << SeparatorBit;

        return bits;
    }

    private static bool TryHandleDirectDigitKeys(DevMenu menu, ushort justPressed)
    {
        for (var digit = 0; digit <= MaxDigit; digit++)
        {
            if ((justPressed & (1 << digit)) == 0) continue;

            EditDigits[_cursorIndex] = (byte)digit;
            _cursorIndex = (_cursorIndex + 1) % DigitCount;
            menu.QueueRedraw();
            return true;
        }

        return false;
    }

    private static bool TryHandleSeparatorOrBackspace(DevMenu menu, ushort justPressed)
    {
        if ((justPressed & (1 << BackspaceBit)) != 0)
        {
            _cursorIndex = (_cursorIndex - 1 + DigitCount) % DigitCount;
            menu.QueueRedraw();
            return true;
        }

        if ((justPressed & (1 << SeparatorBit)) == 0) return false;

        _cursorIndex = _cursorIndex switch
        {
            < FirstOctetEnd => FirstOctetEnd,
            < SecondOctetEnd => SecondOctetEnd,
            < ThirdOctetEnd => ThirdOctetEnd,
            < IpDigitCount => IpDigitCount,
            _ => _cursorIndex
        };

        menu.QueueRedraw();
        return true;
    }

    private static bool TryHandleNavigation(DevMenu menu, InputFrame input)
    {
        if (input.IsPressed(InputAction.Left))
        {
            _cursorIndex = (_cursorIndex - 1 + DigitCount) % DigitCount;
            menu.QueueRedraw();
            return true;
        }

        if (input.IsPressed(InputAction.Right))
        {
            _cursorIndex = (_cursorIndex + 1) % DigitCount;
            menu.QueueRedraw();
            return true;
        }

        if (input.IsPressed(InputAction.Up))
        {
            EditDigits[_cursorIndex] = (byte)((EditDigits[_cursorIndex] + 1) % DecimalBase);
            menu.QueueRedraw();
            return true;
        }

        if (input.IsPressed(InputAction.Down))
        {
            EditDigits[_cursorIndex] = (byte)((EditDigits[_cursorIndex] + MaxDigit) % DecimalBase);
            menu.QueueRedraw();
            return true;
        }

        return false;
    }

    private static void TryHandleActions(
        DevMenu menu,
        Game game,
        InputFrame input,
        Action<string, int> onAddressConfirmed,
        Action<DevMenuLanEndpoint> onEndpointPasted)
    {
        if (input.IsPressed(InputAction.Action3))
        {
            PasteFromClipboard(menu, game, onEndpointPasted);
            return;
        }

        if (input.IsPressed(InputAction.Action2))
        {
            StopEditing();
            menu.QueueRedraw();
            return;
        }

        if (!input.IsPressed(InputAction.Action1) && !input.IsPressed(InputAction.Start)) return;

        ReadValues(out int octet0, out int octet1, out int octet2, out int octet3, out int port, out bool isValid);
        if (isValid)
        {
            onAddressConfirmed($"{octet0}.{octet1}.{octet2}.{octet3}", port);
            StopEditing();
            game.Audio?.PlaySfx(menu.RingRightSound);
        }
        else
        {
            game.Audio?.PlaySfx(menu.FailSound);
        }

        menu.QueueRedraw();
    }

    private static void DrawCursor(DevMenu menu, float startX, string formatted)
    {
        int characterIndex = GetCharacterIndexForCursor(_cursorIndex);
        float prefixWidth = menu.SystemFont.GetStringSize(formatted[..characterIndex], fontSize: FontSize).X;
        string activeChar = DigitStrings[EditDigits[_cursorIndex]];
        float cursorX = startX + prefixWidth;

        menu.DrawString(
            menu.SystemFont,
            new Vector2(cursorX, DisplayY + CursorBaseOffsetY),
            activeChar,
            HorizontalAlignment.Left,
            -1,
            FontSize,
            DevMenu.ColorSelected);

        menu.DrawString(
            menu.SystemFont,
            new Vector2(cursorX, DisplayY + CursorTopOffsetY),
            CursorUpSymbol,
            HorizontalAlignment.Left,
            -1,
            FontSize,
            DevMenu.ColorSelected);

        menu.DrawString(
            menu.SystemFont,
            new Vector2(cursorX, DisplayY + CursorBottomOffsetY),
            CursorDownSymbol,
            HorizontalAlignment.Left,
            -1,
            FontSize,
            DevMenu.ColorSelected);
    }

    private static int GetCharacterIndexForCursor(int cursorIndex) => cursorIndex switch
    {
        < FirstOctetEnd => cursorIndex,
        < SecondOctetEnd => cursorIndex + 1,
        < ThirdOctetEnd => cursorIndex + 2,
        < IpDigitCount => cursorIndex + 3,
        _ => cursorIndex + PortTextOffset
    };

    private static void ReadValues(
        out int octet0,
        out int octet1,
        out int octet2,
        out int octet3,
        out int port,
        out bool isValid)
    {
        octet0 = EditDigits[0] * HundredsPlace + EditDigits[1] * DecimalBase + EditDigits[2];
        octet1 = EditDigits[3] * HundredsPlace + EditDigits[4] * DecimalBase + EditDigits[5];
        octet2 = EditDigits[6] * HundredsPlace + EditDigits[7] * DecimalBase + EditDigits[8];
        octet3 = EditDigits[9] * HundredsPlace + EditDigits[10] * DecimalBase + EditDigits[11];
        port = EditDigits[IpDigitCount] * TenThousandsPlace +
               EditDigits[IpDigitCount + 1] * ThousandsPlace +
               EditDigits[IpDigitCount + 2] * HundredsPlace +
               EditDigits[IpDigitCount + 3] * DecimalBase +
               EditDigits[IpDigitCount + 4];

        isValid = octet0 <= MaxOctetValue &&
                  octet1 <= MaxOctetValue &&
                  octet2 <= MaxOctetValue &&
                  octet3 <= MaxOctetValue &&
                  port is >= MinPort and <= MaxPort;
    }

    private static void WriteFormattedAddress(Span<char> span, byte[] digits)
    {
        var pos = 0;
        for (var i = 0; i < IpDigitCount; i++)
        {
            if (i > 0 && i % DigitsPerOctet == 0)
                span[pos++] = '.';

            span[pos++] = (char)('0' + digits[i]);
        }

        span[pos++] = ' ';
        span[pos++] = ':';
        span[pos++] = ' ';

        for (int i = IpDigitCount; i < DigitCount; i++)
            span[pos++] = (char)('0' + digits[i]);
    }
}
