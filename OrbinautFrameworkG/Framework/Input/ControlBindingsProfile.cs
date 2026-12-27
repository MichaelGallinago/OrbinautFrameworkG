namespace Framework.Input;

/// <summary>
///     Holds configurable control bindings for keyboard, mouse, default gamepad, and per-device gamepad profiles.
/// </summary>
public sealed class ControlBindingsProfile
{
    private static readonly InputBindingTable DefaultKeyboardReference = InputBindingTable.CreateDefaultKeyboard();
    private static readonly InputBindingTable DefaultMouseReference = InputBindingTable.CreateDefaultMouse();
    private static readonly InputBindingTable DefaultGamepadReference = InputBindingTable.CreateDefaultGamepad();

    public InputBindingTable Keyboard { get; } = InputBindingTable.CreateDefaultKeyboard();
    public InputBindingTable Mouse { get; } = InputBindingTable.CreateDefaultMouse();
    public InputBindingTable DefaultGamepad { get; } = InputBindingTable.CreateDefaultGamepad();

    public Dictionary<string, InputBindingTable> GamepadProfiles { get; } = new(StringComparer.Ordinal);

    /// <summary>
    ///     Returns the binding table for <paramref name="profileId" />,
    ///     or <see cref="DefaultGamepad" /> if none is stored.
    /// </summary>
    public InputBindingTable GetGamepadTable(string? profileId)
    {
        if (!string.IsNullOrEmpty(profileId) && GamepadProfiles.TryGetValue(profileId, out InputBindingTable? table))
            return table;

        return DefaultGamepad;
    }

    /// <summary>
    ///     Returns the editable binding table for <paramref name="profileId" />,
    ///     cloning <see cref="DefaultGamepad" /> on demand.
    /// </summary>
    public InputBindingTable GetOrCreateGamepadTable(string? profileId)
    {
        if (string.IsNullOrEmpty(profileId)) return DefaultGamepad;

        if (GamepadProfiles.TryGetValue(profileId, out InputBindingTable? table)) return table;
        table = DefaultGamepad.Clone();
        GamepadProfiles[profileId] = table;

        return table;
    }

    /// <summary>
    ///     Checks whether every <see cref="InputAction" /> has at least one binding across keyboard or mouse.
    /// </summary>
    public bool HasRequiredDesktopBindings()
    {
        for (var i = 0; i < InputFrame.ActionCount; i++)
            if (IsActionMissingOnDesktop((InputAction)i))
                return false;

        return true;
    }

    /// <summary>
    ///     Checks whether <paramref name="action" /> has no bindings on either keyboard or mouse.
    /// </summary>
    public bool IsActionMissingOnDesktop(InputAction action) =>
        !Keyboard.HasAnyBinding(action) && !Mouse.HasAnyBinding(action);

    public void ResetToDefaults()
    {
        Keyboard.CopyFrom(DefaultKeyboardReference);
        Mouse.CopyFrom(DefaultMouseReference);
        DefaultGamepad.CopyFrom(DefaultGamepadReference);
        GamepadProfiles.Clear();
    }

    public void ResetKeyboard() => Keyboard.CopyFrom(DefaultKeyboardReference);

    public void ResetMouse() => Mouse.CopyFrom(DefaultMouseReference);

    public void ResetGamepad(string? profileId)
    {
        if (string.IsNullOrEmpty(profileId))
            DefaultGamepad.CopyFrom(DefaultGamepadReference);
        else
            GetOrCreateGamepadTable(profileId).CopyFrom(DefaultGamepadReference);
    }

    public bool IsDefaultKeyboard() => Keyboard.ContentEquals(DefaultKeyboardReference);

    public bool IsDefaultMouse() => Mouse.ContentEquals(DefaultMouseReference);

    public bool IsDefaultGamepad() => DefaultGamepad.ContentEquals(DefaultGamepadReference);

    public bool IsAllDefault()
    {
        if (!IsDefaultKeyboard() || !IsDefaultMouse() || !IsDefaultGamepad())
            return false;

        foreach (InputBindingTable table in GamepadProfiles.Values)
            if (!table.ContentEquals(DefaultGamepadReference))
                return false;

        return true;
    }

    public void CopyFrom(ControlBindingsProfile source)
    {
        Keyboard.CopyFrom(source.Keyboard);
        Mouse.CopyFrom(source.Mouse);
        DefaultGamepad.CopyFrom(source.DefaultGamepad);

        GamepadProfiles.Clear();
        foreach (KeyValuePair<string, InputBindingTable> entry in source.GamepadProfiles)
            GamepadProfiles[entry.Key] = entry.Value.Clone();
    }

    public ControlBindingsProfile Clone()
    {
        var copy = new ControlBindingsProfile();
        copy.CopyFrom(this);
        return copy;
    }
}
