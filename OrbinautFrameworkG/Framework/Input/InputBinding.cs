using System.Globalization;
using Godot;

namespace Framework.Input;

/// <summary>
///     Single hardware binding entry for keyboard, mouse, or gamepad input.
/// </summary>
public readonly struct InputBinding(InputBindingKind kind, int code) : IEquatable<InputBinding>
{
    private const string EmptyDisplay = "---";
    private const int MouseExtraButtonOffset = 4;
    private const string KeyPrefix = "K:";
    private const string MousePrefix = "M:";
    private const string GamepadButtonPrefix = "GB:";
    private const string GamepadAxisNegativePrefix = "GA-:";
    private const string GamepadAxisPositivePrefix = "GA+:";

    public static InputBinding None => default;

    public InputBindingKind Kind { get; } = kind;

    public int Code { get; } = code;

    public bool IsEmpty => Kind == InputBindingKind.None;

    public static InputBinding FromKey(Key key) =>
        key == Key.None ? None : new InputBinding(InputBindingKind.Key, (int)key);

    public static InputBinding FromMouseButton(int buttonIndex) =>
        buttonIndex <= 0 ? None : new InputBinding(InputBindingKind.MouseButton, buttonIndex);

    public static InputBinding FromGamepadButton(int buttonIndex) =>
        buttonIndex < 0 ? None : new InputBinding(InputBindingKind.GamepadButton, buttonIndex);

    public static InputBinding FromGamepadAxis(int axisIndex, bool positive) =>
        axisIndex < 0
            ? None
            : new InputBinding(
                positive ? InputBindingKind.GamepadAxisPositive : InputBindingKind.GamepadAxisNegative,
                axisIndex);

    /// <summary>
    ///     Serialises this binding into a compact INI token, or an empty string if unbound.
    /// </summary>
    public string Serialize() => Kind switch
    {
        InputBindingKind.Key => KeyPrefix + Code.ToString(CultureInfo.InvariantCulture),
        InputBindingKind.MouseButton => MousePrefix + Code.ToString(CultureInfo.InvariantCulture),
        InputBindingKind.GamepadButton => GamepadButtonPrefix + Code.ToString(CultureInfo.InvariantCulture),
        InputBindingKind.GamepadAxisNegative => GamepadAxisNegativePrefix + Code.ToString(CultureInfo.InvariantCulture),
        InputBindingKind.GamepadAxisPositive => GamepadAxisPositivePrefix + Code.ToString(CultureInfo.InvariantCulture),
        _ => string.Empty
    };

    /// <summary>
    ///     Parses a compact INI token into an <see cref="InputBinding" />.
    /// </summary>
    public static bool TryParse(ReadOnlySpan<char> token, out InputBinding binding)
    {
        ReadOnlySpan<char> trimmed = token.Trim();
        if (trimmed.IsEmpty)
        {
            binding = None;
            return true;
        }

        if (TryParsePrefixed(trimmed, KeyPrefix, InputBindingKind.Key, 1, out binding)) return true;
        if (TryParsePrefixed(trimmed, MousePrefix, InputBindingKind.MouseButton, 1, out binding)) return true;
        if (TryParsePrefixed(trimmed, GamepadButtonPrefix, InputBindingKind.GamepadButton, 0, out binding)) return true;
        if (TryParsePrefixed(trimmed, GamepadAxisNegativePrefix, InputBindingKind.GamepadAxisNegative, 0, out binding))
            return true;
        if (TryParsePrefixed(trimmed, GamepadAxisPositivePrefix, InputBindingKind.GamepadAxisPositive, 0, out binding))
            return true;

        binding = None;
        return false;
    }

    /// <summary>
    ///     Formats a short uppercase label suitable for the controls table.
    /// </summary>
    public string FormatDisplayName() => Kind switch
    {
        InputBindingKind.Key => FormatKey((Key)Code),
        InputBindingKind.MouseButton => FormatMouseButton(Code),
        InputBindingKind.GamepadButton => FormatGamepadButton(Code),
        InputBindingKind.GamepadAxisNegative => FormatGamepadAxis(Code, false),
        InputBindingKind.GamepadAxisPositive => FormatGamepadAxis(Code, true),
        _ => EmptyDisplay
    };

    public bool Equals(InputBinding other) => Kind == other.Kind && Code == other.Code;

    public override bool Equals(object? obj) => obj is InputBinding other && Equals(other);

    public override int GetHashCode() => HashCode.Combine((byte)Kind, Code);

    public static bool operator ==(InputBinding left, InputBinding right) => left.Equals(right);

    public static bool operator !=(InputBinding left, InputBinding right) => !left.Equals(right);

    private static bool TryParsePrefixed(
        ReadOnlySpan<char> text,
        string prefix,
        InputBindingKind kind,
        int minValue,
        out InputBinding binding)
    {
        if (!text.StartsWith(prefix, StringComparison.Ordinal))
        {
            binding = None;
            return false;
        }

        if (int.TryParse(text[prefix.Length..], NumberStyles.Integer, CultureInfo.InvariantCulture, out int code) &&
            code >= minValue)
        {
            binding = new InputBinding(kind, code);
            return true;
        }

        binding = None;
        return false;
    }

    private static string FormatKey(Key key)
    {
        string? shortName = TryGetShortKeyName(key);
        if (shortName is not null) return shortName;

        string raw = OS.GetKeycodeString(key);
        if (string.IsNullOrWhiteSpace(raw))
            return "K" + ((int)key).ToString(CultureInfo.InvariantCulture);

        string upper = raw.ToUpperInvariant();
        return upper.Length <= 7 ? upper : upper[..7];
    }

    private static string? TryGetShortKeyName(Key key) => key switch
    {
        Key.Up => "UP",
        Key.Down => "DOWN",
        Key.Left => "LEFT",
        Key.Right => "RIGHT",
        Key.Enter => "ENTER",
        Key.KpEnter => "KP ENT",
        Key.Space => "SPACE",
        Key.Escape => "ESC",
        Key.Tab => "TAB",
        Key.Backspace => "BKSP",
        Key.Delete => "DEL",
        Key.Insert => "INS",
        Key.Pageup => "PGUP",
        Key.Pagedown => "PGDN",
        Key.Shift => "SHIFT",
        Key.Ctrl => "CTRL",
        Key.Alt => "ALT",
        Key.Capslock => "CAPS",
        _ => null
    };

    private static string FormatMouseButton(int buttonIndex) => buttonIndex switch
    {
        (int)MouseButton.Left => "LMB",
        (int)MouseButton.Right => "RMB",
        (int)MouseButton.Middle => "MMB",
        (int)MouseButton.WheelUp => "WHL UP",
        (int)MouseButton.WheelDown => "WHL DN",
        (int)MouseButton.WheelLeft => "WHL LT",
        (int)MouseButton.WheelRight => "WHL RT",
        >= (int)MouseButton.Xbutton1 =>
            "MB" + (buttonIndex - MouseExtraButtonOffset).ToString(CultureInfo.InvariantCulture),
        _ => "M" + buttonIndex.ToString(CultureInfo.InvariantCulture)
    };

    private static string FormatGamepadButton(int buttonIndex) => buttonIndex switch
    {
        (int)JoyButton.A => "A",
        (int)JoyButton.B => "B",
        (int)JoyButton.X => "X",
        (int)JoyButton.Y => "Y",
        (int)JoyButton.Back => "BACK",
        (int)JoyButton.Guide => "GUIDE",
        (int)JoyButton.Start => "START",
        (int)JoyButton.LeftStick => "L3",
        (int)JoyButton.RightStick => "R3",
        (int)JoyButton.LeftShoulder => "LB",
        (int)JoyButton.RightShoulder => "RB",
        (int)JoyButton.DpadUp => "D-UP",
        (int)JoyButton.DpadDown => "D-DN",
        (int)JoyButton.DpadLeft => "D-LT",
        (int)JoyButton.DpadRight => "D-RT",
        (int)JoyButton.Misc1 => "MISC",
        (int)JoyButton.Touchpad => "TOUCH",
        _ => "BTN" + (buttonIndex + 1).ToString(CultureInfo.InvariantCulture)
    };

    private static string FormatGamepadAxis(int axisIndex, bool positive) => (axisIndex, positive) switch
    {
        ((int)JoyAxis.LeftX, false) => "LS LT",
        ((int)JoyAxis.LeftX, true) => "LS RT",
        ((int)JoyAxis.LeftY, false) => "LS UP",
        ((int)JoyAxis.LeftY, true) => "LS DN",
        ((int)JoyAxis.RightX, false) => "RS LT",
        ((int)JoyAxis.RightX, true) => "RS RT",
        ((int)JoyAxis.RightY, false) => "RS UP",
        ((int)JoyAxis.RightY, true) => "RS DN",
        ((int)JoyAxis.TriggerLeft, true) => "LT",
        ((int)JoyAxis.TriggerRight, true) => "RT",
        _ => "AX" + axisIndex.ToString(CultureInfo.InvariantCulture) + (positive ? "+" : "-")
    };
}
