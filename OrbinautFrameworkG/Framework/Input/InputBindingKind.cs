namespace Framework.Input;

/// <summary>
///     Identifies the hardware input source stored in an <see cref="InputBinding" />.
/// </summary>
public enum InputBindingKind : byte
{
    None = 0,
    Key = 1,
    MouseButton = 2,
    GamepadButton = 3,
    GamepadAxisNegative = 4,
    GamepadAxisPositive = 5
}
