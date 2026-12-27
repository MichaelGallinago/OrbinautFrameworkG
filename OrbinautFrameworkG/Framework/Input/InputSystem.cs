using Framework.Save;
using Framework.Utilities;
using Godot;
using Array = System.Array;

namespace Framework.Input;

/// <summary>
///     Manages per-player input slots, hardware device polling, custom control bindings, and gamepad rumble timers.
/// </summary>
public sealed class InputSystem
{
    public const int SlotCount = 4;
    public const int KeyboardSlot = 0;
    public const float RumbleLight = 0.1f;
    public const float RumbleMedium = 0.3f;
    public const float RumbleStrong = 0.6f;
    public const float AxisDeadzone = 0.15f;

    private const int StoppedRumbleFrames = -1;
    private const float TicksPerSecond = 60f;

    private readonly int[] _rumbleFramesLeft = new int[SlotCount];
    private readonly InputFrame[] _slots = new InputFrame[SlotCount];

    private int _activeRumbleMask;
    private InputFrame _menuFallbackFrame;

    /// <summary>
    ///     Godot input action names indexed by <see cref="InputAction" />.
    /// </summary>
    public static ReadOnlySpan<StringName> ActionNames => HardwareInputReader.ActionNames;

    /// <summary>
    ///     Whether lockstep network mode owns the input slots.
    /// </summary>
    public bool LockstepActive { get; set; }

    /// <summary>
    ///     Returns the current input frame (both held and newly pressed bits) for <paramref name="slot" />.
    /// </summary>
    public InputFrame Check(int slot) => IsValidSlot(slot) ? _slots[slot] : default;

    /// <summary>
    ///     Alias for <see cref="Check" />; returns the current input frame for <paramref name="slot" />.
    /// </summary>
    public InputFrame CheckPressed(int slot) => Check(slot);

    /// <summary>
    ///     Retrieves the current menu input state for <paramref name="slot" />, merging emergency fallback bindings
    ///     for any action that has no active hardware binding.
    /// </summary>
    public InputFrame CheckMenu(int slot)
    {
        InputFrame frame = Check(slot);
        if (slot != KeyboardSlot || _menuFallbackFrame is { Down: 0, Press: 0 }) return frame;

        uint down = InputFrame.CancelOpposites(frame.Down | _menuFallbackFrame.Down);
        uint press = InputFrame.CancelOpposites(frame.Press | _menuFallbackFrame.Press);
        return new InputFrame(down, press);
    }

    /// <summary>
    ///     Clears the newly-pressed action bits for <paramref name="slot" /> while keeping held-down bits intact.
    /// </summary>
    public void ResetPressed(int slot)
    {
        if (!IsValidSlot(slot)) return;
        _slots[slot] = InputFrame.WithPress(_slots[slot], 0);
        if (slot == KeyboardSlot)
            _menuFallbackFrame = InputFrame.WithPress(_menuFallbackFrame, 0);
    }

    /// <summary>
    ///     Clears held and pressed states for all input slots and simulates key release events for all bound keys.
    /// </summary>
    public void ResetAll()
    {
        HardwareInputReader.ReleaseBoundKeyboardKeys(Settings.Controls.Keyboard);
        HardwareInputReader.ReleaseActiveActions();
        HardwareInputReader.InvalidateFrameCache();
        Godot.Input.FlushBufferedEvents();
        Array.Clear(_slots, 0, _slots.Length);
        _menuFallbackFrame = default;
    }

    /// <summary>
    ///     Replaces the cached input frame for <paramref name="slot" />.
    /// </summary>
    public void SetSlot(int slot, InputFrame frame)
    {
        if (!IsValidSlot(slot)) return;
        _slots[slot] = frame;
    }

    /// <summary>
    ///     Returns the Godot input action name associated with <paramref name="action" />.
    /// </summary>
    public static StringName GetActionName(InputAction action) => HardwareInputReader.GetActionName(action);

    /// <summary>
    ///     Returns all currently connected known gamepads with their resolved persistent profile identifiers.
    /// </summary>
    public static IReadOnlyList<ConnectedGamepadInfo> GetConnectedGamepads() => GamepadRegistry.GetConnectedGamepads();

    /// <summary>
    ///     Refreshes cached per-slot gamepad binding tables
    ///     and mouse InputMap events after <see cref="Settings.Controls" /> changes.
    /// </summary>
    public static void RefreshBindings()
    {
        HardwareInputReader.SyncInputMapMouseBindings();
        GamepadRegistry.RefreshSlotTables();
    }

    /// <summary>
    ///     Determines whether a known hardware gamepad is connected at <paramref name="device" />.
    /// </summary>
    public static bool IsGamepadConnected(int device) => GamepadRegistry.IsConnected(device);

    /// <summary>
    ///     Returns the hardware device name for the gamepad connected at <paramref name="device" />.
    /// </summary>
    public static string GetGamepadName(int device) => GamepadRegistry.GetGamepadName(device);

    /// <summary>
    ///     Determines whether any gamepad binding mapped to
    ///     <paramref name="action" /> is held on <paramref name="device" />.
    /// </summary>
    public static bool IsGamepadButtonPressed(int device, InputAction action) =>
        HardwareInputReader.IsGamepadButtonPressed(device, action);

    /// <summary>
    ///     Reads the horizontal left-stick axis value for <paramref name="device" />.
    /// </summary>
    public static float GetGamepadStickX(int device) =>
        !IsGamepadConnected(device) ? 0f : Godot.Input.GetJoyAxis(device, JoyAxis.LeftX);

    /// <summary>
    ///     Reads the vertical left-stick axis value for <paramref name="device" />.
    /// </summary>
    public static float GetGamepadStickY(int device) =>
        !IsGamepadConnected(device) ? 0f : Godot.Input.GetJoyAxis(device, JoyAxis.LeftY);

    /// <summary>
    ///     Determines whether the default physical keyboard key at index <paramref name="key" /> is currently pressed.
    /// </summary>
    public static bool IsKeyboardKeyPressed(int key) => HardwareInputReader.IsDefaultKeyboardKeyPressed(key);

    /// <summary>
    ///     Sets a rumble effect for the specified input slot.
    /// </summary>
    public void SetRumble(int slot, float time, float leftMotor) => SetRumble(slot, time, leftMotor, leftMotor);

    /// <summary>
    ///     Sets a rumble effect for the specified input slot with distinct motor intensities.
    /// </summary>
    public void SetRumble(int slot, float time, float leftMotor, float rightMotor)
    {
        if (!IsValidSlot(slot) || !Settings.GamepadRumble) return;

        int gamepadIndex = GamepadRegistry.GetGamepadIndex(slot);
        if (gamepadIndex == GamepadRegistry.NoGamepad) return;

        Godot.Input.StartJoyVibration(
            gamepadIndex, MathG.Clamp01(leftMotor), MathG.Clamp01(rightMotor), time);
        _rumbleFramesLeft[slot] = (int)MathF.Round(time * TicksPerSecond);
        _activeRumbleMask |= 1 << slot;
    }

    /// <summary>
    ///     Advances rumble timers and polls local hardware devices when lockstep is inactive.
    /// </summary>
    public void Update(bool advanceBaseStep = true)
    {
        if (advanceBaseStep)
            UpdateRumble();

        if (LockstepActive) return;

        GamepadRegistry.EnsureTracking();
        UpdateSlot(KeyboardSlot);
        _menuFallbackFrame = HardwareInputReader.SampleMenuFallback(_menuFallbackFrame);

        if (GamepadRegistry.HasAnyConnectedSlots)
            for (var slot = 1; slot < SlotCount; slot++)
                UpdateSlot(slot);
        else
            for (var slot = 1; slot < SlotCount; slot++)
                if (_slots[slot].Down != 0 || _slots[slot].Press != 0)
                    _slots[slot] = default;
    }

    /// <summary>
    ///     Samples hardware input devices for the given slot comparing against a specified previous down mask.
    /// </summary>
    public static InputFrame SampleHardwareInput(int slot, uint previousDown) =>
        HardwareInputReader.SampleHardwareInput(slot, previousDown);

    /// <summary>
    ///     Checks whether any hardware gamepad is currently connected.
    /// </summary>
    public static bool HasConnectedGamepad() => GamepadRegistry.HasConnectedGamepad();

    /// <summary>
    ///     Computes a bitmask of actions that currently have no bindings across active local devices.
    /// </summary>
    public static uint ComputeUnboundActionMask() => HardwareInputReader.ComputeUnboundActionMask();

    private static bool IsValidSlot(int slot) => slot is >= 0 and < SlotCount;

    private void UpdateRumble()
    {
        if (_activeRumbleMask == 0) return;

        for (var slot = 0; slot < SlotCount; slot++)
        {
            int bit = 1 << slot;
            if ((_activeRumbleMask & bit) == 0) continue;

            if (--_rumbleFramesLeft[slot] > 0) continue;

            int gamepadIndex = GamepadRegistry.GetGamepadIndex(slot);
            if (gamepadIndex != GamepadRegistry.NoGamepad)
                Godot.Input.StopJoyVibration(gamepadIndex);

            _rumbleFramesLeft[slot] = StoppedRumbleFrames;
            _activeRumbleMask &= ~bit;
        }
    }

    private void UpdateSlot(int slot) => _slots[slot] = SampleHardwareInput(slot, _slots[slot].Down);

    /// <summary>
    ///     Occurs after the tracked set of connected hardware gamepads changes.
    /// </summary>
    public static event Action? GamepadConnectionChanged
    {
        add => GamepadRegistry.ConnectionChanged += value;
        remove => GamepadRegistry.ConnectionChanged -= value;
    }
}
