using Godot;

namespace Framework.Input;

/// <summary>
///     Stores up to <see cref="SlotsPerAction" /> hardware bindings for each <see cref="InputAction" /> on one device.
/// </summary>
public sealed class InputBindingTable
{
    public const int SlotsPerAction = 3;
    public const int TotalCellCount = InputFrame.ActionCount * SlotsPerAction;

    private readonly InputBinding[] _cells = new InputBinding[TotalCellCount];

    public InputBinding Get(InputAction action, int slot) =>
        IsValidSlot(slot) ? _cells[CellIndex(action, slot)] : InputBinding.None;

    /// <summary>
    ///     Assigns <paramref name="binding" /> to (<paramref name="action" />, <paramref name="slot" />).
    ///     Any existing cell in this table holding the same binding is cleared.
    /// </summary>
    public void Set(InputAction action, int slot, InputBinding binding)
    {
        if (!IsValidSlot(slot)) return;

        int targetIndex = CellIndex(action, slot);
        if (!binding.IsEmpty)
            for (var i = 0; i < TotalCellCount; i++)
                if (i != targetIndex && _cells[i] == binding)
                    _cells[i] = InputBinding.None;

        _cells[targetIndex] = binding;
    }

    public void Clear(InputAction action, int slot)
    {
        if (!IsValidSlot(slot)) return;
        _cells[CellIndex(action, slot)] = InputBinding.None;
    }

    public void ClearAll() => Array.Clear(_cells);

    public bool HasAnyBinding(InputAction action)
    {
        int start = (int)action * SlotsPerAction;
        for (var i = 0; i < SlotsPerAction; i++)
            if (!_cells[start + i].IsEmpty)
                return true;

        return false;
    }

    public bool HasAnyBindings()
    {
        for (var i = 0; i < TotalCellCount; i++)
            if (!_cells[i].IsEmpty)
                return true;

        return false;
    }

    public ReadOnlySpan<InputBinding> AsSpan() => _cells;

    public void CopyFrom(InputBindingTable source) => Array.Copy(source._cells, _cells, TotalCellCount);

    public InputBindingTable Clone()
    {
        var copy = new InputBindingTable();
        copy.CopyFrom(this);
        return copy;
    }

    public bool ContentEquals(InputBindingTable other) => _cells.AsSpan().SequenceEqual(other._cells);

    /// <summary>
    ///     Serialises the binding slots for <paramref name="action" /> as a comma-separated string.
    /// </summary>
    public string SerializeAction(InputAction action)
    {
        int start = (int)action * SlotsPerAction;
        return $"{_cells[start].Serialize()},{_cells[start + 1].Serialize()},{_cells[start + 2].Serialize()}";
    }

    /// <summary>
    ///     Deserialises a comma-separated binding triple into <paramref name="action" />.
    /// </summary>
    public void DeserializeAction(InputAction action, ReadOnlySpan<char> serialized)
    {
        int start = (int)action * SlotsPerAction;
        for (var i = 0; i < SlotsPerAction; i++)
            _cells[start + i] = InputBinding.None;

        ReadOnlySpan<char> remaining = serialized;
        for (var slot = 0; slot < SlotsPerAction; slot++)
        {
            int commaIndex = remaining.IndexOf(',');
            ReadOnlySpan<char> token = commaIndex >= 0 ? remaining[..commaIndex] : remaining;
            if (InputBinding.TryParse(token, out InputBinding parsed) && !parsed.IsEmpty)
                Set(action, slot, parsed);

            if (commaIndex < 0) break;
            remaining = remaining[(commaIndex + 1)..];
        }
    }

    public static InputBindingTable CreateDefaultKeyboard()
    {
        var table = new InputBindingTable();
        table.Set(InputAction.Up, 0, InputBinding.FromKey(Key.Up));
        table.Set(InputAction.Down, 0, InputBinding.FromKey(Key.Down));
        table.Set(InputAction.Left, 0, InputBinding.FromKey(Key.Left));
        table.Set(InputAction.Right, 0, InputBinding.FromKey(Key.Right));
        table.Set(InputAction.Action1, 0, InputBinding.FromKey(Key.A));
        table.Set(InputAction.Action1, 1, InputBinding.FromKey(Key.Z));
        table.Set(InputAction.Action2, 0, InputBinding.FromKey(Key.S));
        table.Set(InputAction.Action2, 1, InputBinding.FromKey(Key.X));
        table.Set(InputAction.Action3, 0, InputBinding.FromKey(Key.D));
        table.Set(InputAction.Action3, 1, InputBinding.FromKey(Key.C));
        table.Set(InputAction.Start, 0, InputBinding.FromKey(Key.Enter));
        return table;
    }

    public static InputBindingTable CreateDefaultMouse() => new();

    public static InputBindingTable CreateDefaultGamepad()
    {
        var table = new InputBindingTable();
        table.Set(InputAction.Up, 0, InputBinding.FromGamepadButton((int)JoyButton.DpadUp));
        table.Set(InputAction.Up, 1, InputBinding.FromGamepadAxis((int)JoyAxis.LeftY, false));
        table.Set(InputAction.Down, 0, InputBinding.FromGamepadButton((int)JoyButton.DpadDown));
        table.Set(InputAction.Down, 1, InputBinding.FromGamepadAxis((int)JoyAxis.LeftY, true));
        table.Set(InputAction.Left, 0, InputBinding.FromGamepadButton((int)JoyButton.DpadLeft));
        table.Set(InputAction.Left, 1, InputBinding.FromGamepadAxis((int)JoyAxis.LeftX, false));
        table.Set(InputAction.Right, 0, InputBinding.FromGamepadButton((int)JoyButton.DpadRight));
        table.Set(InputAction.Right, 1, InputBinding.FromGamepadAxis((int)JoyAxis.LeftX, true));
        table.Set(InputAction.Action1, 0, InputBinding.FromGamepadButton((int)JoyButton.A));
        table.Set(InputAction.Action2, 0, InputBinding.FromGamepadButton((int)JoyButton.B));
        table.Set(InputAction.Action3, 0, InputBinding.FromGamepadButton((int)JoyButton.X));
        table.Set(InputAction.Start, 0, InputBinding.FromGamepadButton((int)JoyButton.Start));
        return table;
    }

    private static bool IsValidSlot(int slot) => (uint)slot < SlotsPerAction;

    private static int CellIndex(InputAction action, int slot) => (int)action * SlotsPerAction + slot;
}
