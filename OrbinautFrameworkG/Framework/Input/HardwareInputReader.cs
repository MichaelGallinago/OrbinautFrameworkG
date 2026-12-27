using Framework.Save;
using Framework.Utilities;
using Godot;

namespace Framework.Input;

/// <summary>
///     Synchronises Godot InputMap mouse bindings and polls hardware input devices without hot-path allocations.
/// </summary>
public static class HardwareInputReader
{
    private const int HardwareMouseDeviceId = (int)InputEvent.DeviceIdMouse;
    private const float DirectionalDiagonalRatio = 0.55f;

    private static readonly (Key Key, InputAction Action)[] DefaultKeyboardBindings =
    [
        (Key.Up, InputAction.Up),
        (Key.Down, InputAction.Down),
        (Key.Left, InputAction.Left),
        (Key.Right, InputAction.Right),
        (Key.A, InputAction.Action1),
        (Key.Z, InputAction.Action1),
        (Key.S, InputAction.Action2),
        (Key.X, InputAction.Action2),
        (Key.D, InputAction.Action3),
        (Key.C, InputAction.Action3),
        (Key.Enter, InputAction.Start)
    ];

    private static readonly (Key Key, InputAction Action)[] FallbackMenuKeys =
    [
        (Key.Up, InputAction.Up),
        (Key.Down, InputAction.Down),
        (Key.Left, InputAction.Left),
        (Key.Right, InputAction.Right),
        (Key.A, InputAction.Action1),
        (Key.Z, InputAction.Action1),
        (Key.Enter, InputAction.Action1),
        (Key.S, InputAction.Action2),
        (Key.X, InputAction.Action2),
        (Key.Escape, InputAction.Action2),
        (Key.D, InputAction.Action3),
        (Key.C, InputAction.Action3),
        (Key.Enter, InputAction.Start)
    ];

    private static readonly JoyButton[] DefaultGamepadButtons =
    [
        JoyButton.DpadUp, JoyButton.DpadDown, JoyButton.DpadLeft, JoyButton.DpadRight,
        JoyButton.A, JoyButton.B, JoyButton.X, JoyButton.Start
    ];

    private static readonly StringName[] ActionNameTable =
    [
        "up", "down", "left", "right", "action1", "action2", "action3", "start"
    ];

    private static bool _inputMapSynced;
    private static uint _mouseWheelActionMask;
    private static ulong _cachedProcessFrame = ulong.MaxValue;
    private static bool _hasKeyboardAndActionCache;
    private static uint _cachedKeyboardBits;
    private static uint _cachedActionBits;
    private static bool _hasFallbackKeyboardCache;
    private static uint _cachedFallbackKeyboardBits;
    private static int _cachedFallbackGamepadDevice = -2;
    private static uint _cachedFallbackGamepadBits;
    private static readonly int[] CachedGamepadDeviceIds = [-2, -2, -2, -2];
    private static readonly uint[] CachedGamepadBits = new uint[4];

    /// <summary>
    ///     Godot input action names indexed by <see cref="InputAction" />.
    /// </summary>
    public static ReadOnlySpan<StringName> ActionNames => ActionNameTable;

    public static bool AllowRenderFrameCache { get; set; }

    /// <summary>
    ///     Returns the Godot input action name associated with <paramref name="action" />.
    /// </summary>
    public static StringName GetActionName(InputAction action) => ActionNameTable[(int)action];

    /// <summary>
    ///     Determines whether the default physical keyboard key at index <paramref name="key" /> is currently pressed.
    /// </summary>
    public static bool IsDefaultKeyboardKeyPressed(int key) =>
        (uint)key < (uint)DefaultKeyboardBindings.Length &&
        Godot.Input.IsPhysicalKeyPressed(DefaultKeyboardBindings[key].Key);

    /// <summary>
    ///     Determines whether any gamepad binding mapped to
    ///     <paramref name="action" /> is held on <paramref name="device" />.
    /// </summary>
    public static bool IsGamepadButtonPressed(int device, InputAction action)
    {
        if (!GamepadRegistry.IsConnected(device)) return false;

        InputBindingTable table = GamepadRegistry.GetTableForSlot(device);
        for (var slot = 0; slot < InputBindingTable.SlotsPerAction; slot++)
        {
            InputBinding binding = table.Get(action, slot);
            if (binding.Kind == InputBindingKind.GamepadButton &&
                Godot.Input.IsJoyButtonPressed(device, (JoyButton)binding.Code))
                return true;
        }

        return false;
    }

    /// <summary>
    ///     Synchronises Godot InputMap mouse bindings on first access.
    /// </summary>
    public static void EnsureInputMapSynced()
    {
        if (!_inputMapSynced)
            SyncInputMapMouseBindings();
    }

    /// <summary>
    ///     Rebuilds Godot InputMap mouse button events from <see cref="Settings.Controls" />.
    /// </summary>
    public static void SyncInputMapMouseBindings()
    {
        InvalidateFrameCache();
        _inputMapSynced = true;
        _mouseWheelActionMask = 0;
        bool includeMouse = !PlatformInfo.IsMobilePlatform;
        InputBindingTable mouse = Settings.Controls.Mouse;

        for (var i = 0; i < ActionNameTable.Length; i++)
        {
            StringName actionName = ActionNameTable[i];
            if (!InputMap.HasAction(actionName))
                InputMap.AddAction(actionName);

            InputMap.ActionEraseEvents(actionName);
            if (!includeMouse) continue;

            var action = (InputAction)i;
            for (var slot = 0; slot < InputBindingTable.SlotsPerAction; slot++)
            {
                InputBinding binding = mouse.Get(action, slot);
                if (binding.Kind != InputBindingKind.MouseButton) continue;

                if (IsMouseWheelButton(binding.Code))
                    _mouseWheelActionMask |= 1u << i;

                InputMap.ActionAddEvent(actionName, new InputEventMouseButton
                {
                    Device = HardwareMouseDeviceId,
                    ButtonIndex = (MouseButton)binding.Code
                });
            }
        }
    }

    /// <summary>
    ///     Emits synthetic key release events for all keyboard keys bound in <paramref name="keyboard" />.
    /// </summary>
    public static void ReleaseBoundKeyboardKeys(InputBindingTable keyboard)
    {
        ReadOnlySpan<InputBinding> cells = keyboard.AsSpan();
        foreach (InputBinding binding in cells)
        {
            if (binding.Kind != InputBindingKind.Key) continue;

            var key = (Key)binding.Code;
            var keyRelease = new InputEventKey
            {
                PhysicalKeycode = key,
                Keycode = key,
                Pressed = false
            };
            Godot.Input.ParseInputEvent(keyRelease);
        }
    }

    /// <summary>
    ///     Releases any Godot InputMap actions that are currently held down.
    /// </summary>
    public static void ReleaseActiveActions()
    {
        foreach (StringName actionName in ActionNameTable)
            if (Godot.Input.IsActionPressed(actionName))
                Godot.Input.ActionRelease(actionName);
    }

    /// <summary>
    ///     Computes a bitmask of actions that currently have no bindings across active local devices.
    /// </summary>
    public static uint ComputeUnboundActionMask()
    {
        InputBindingTable keyboard = Settings.Controls.Keyboard;
        InputBindingTable mouse = Settings.Controls.Mouse;
        int gamepadIndex = GamepadRegistry.GetGamepadIndex(InputSystem.KeyboardSlot);
        InputBindingTable? gamepad = gamepadIndex != GamepadRegistry.NoGamepad
            ? GamepadRegistry.GetTableForSlot(gamepadIndex)
            : null;
        bool desktopInputActive = !PlatformInfo.IsMobilePlatform;

        var missing = 0u;
        for (var i = 0; i < InputFrame.ActionCount; i++)
        {
            var action = (InputAction)i;
            bool bound = (desktopInputActive && (keyboard.HasAnyBinding(action) || mouse.HasAnyBinding(action))) ||
                         (gamepad is not null && gamepad.HasAnyBinding(action));
            if (!bound)
                missing |= InputFrame.GetBit(action);
        }

        return missing;
    }

    /// <summary>
    ///     Samples hardware input devices for <paramref name="slot" />, comparing against
    ///     <paramref name="previousDown" />.
    /// </summary>
    public static InputFrame SampleHardwareInput(int slot, uint previousDown)
    {
        if (slot is < 0 or >= InputSystem.SlotCount) return default;

        GamepadRegistry.EnsureTracking();

        bool useCache = AllowRenderFrameCache;
        if (useCache) SyncFrameCache();

        int gamepadIndex = GamepadRegistry.GetGamepadIndex(slot);
        var held = 0u;
        if (gamepadIndex != GamepadRegistry.NoGamepad)
        {
            if (useCache && (uint)slot < (uint)CachedGamepadDeviceIds.Length)
            {
                if (CachedGamepadDeviceIds[slot] == gamepadIndex)
                {
                    held = CachedGamepadBits[slot];
                }
                else
                {
                    held = ReadGamepadBits(gamepadIndex);
                    CachedGamepadDeviceIds[slot] = gamepadIndex;
                    CachedGamepadBits[slot] = held;
                }
            }
            else
            {
                held = ReadGamepadBits(gamepadIndex);
            }
        }

        if (slot == InputSystem.KeyboardSlot)
        {
            if (useCache)
            {
                if (!_hasKeyboardAndActionCache)
                {
                    _cachedKeyboardBits = ReadKeyboardBits();
                    _cachedActionBits = ReadActionBits();
                    _hasKeyboardAndActionCache = true;
                }

                held |= _cachedKeyboardBits | _cachedActionBits;
            }
            else
            {
                held |= ReadKeyboardBits();
                held |= ReadActionBits();
            }
        }

        uint pressed = held & ~previousDown;
        return new InputFrame(InputFrame.CancelOpposites(held), InputFrame.CancelOpposites(pressed));
    }

    /// <summary>
    ///     Samples emergency fallback menu input for unbound actions,
    ///     comparing against <paramref name="previousFallback" />.
    /// </summary>
    public static InputFrame SampleMenuFallback(InputFrame previousFallback)
    {
        uint missingMask = ComputeUnboundActionMask();
        if (missingMask == 0) return default;

        bool useCache = AllowRenderFrameCache;
        if (useCache) SyncFrameCache();

        var held = 0u;
        if (!PlatformInfo.IsMobilePlatform)
        {
            if (useCache)
            {
                if (!_hasFallbackKeyboardCache)
                {
                    _cachedFallbackKeyboardBits = ReadFallbackMenuKeyboardBits();
                    _hasFallbackKeyboardCache = true;
                }

                held |= _cachedFallbackKeyboardBits;
            }
            else
            {
                held |= ReadFallbackMenuKeyboardBits();
            }
        }

        int gamepadIndex = GamepadRegistry.GetGamepadIndex(InputSystem.KeyboardSlot);
        if (gamepadIndex != GamepadRegistry.NoGamepad)
        {
            if (useCache)
            {
                if (_cachedFallbackGamepadDevice != gamepadIndex)
                {
                    _cachedFallbackGamepadDevice = gamepadIndex;
                    _cachedFallbackGamepadBits = ReadFallbackGamepadBits(gamepadIndex);
                }

                held |= _cachedFallbackGamepadBits;
            }
            else
            {
                held |= ReadFallbackGamepadBits(gamepadIndex);
            }
        }

        held &= missingMask;
        uint pressed = held & ~previousFallback.Down;
        uint down = InputFrame.CancelOpposites(held);
        uint press = InputFrame.CancelOpposites(pressed);
        return new InputFrame(down, press);
    }

    /// <summary>
    ///     Clears the per-frame hardware input cache so the next sample re-reads device state.
    /// </summary>
    public static void InvalidateFrameCache()
    {
        _cachedProcessFrame = ulong.MaxValue;
        ResetFrameCacheFlags();
    }

    private static void SyncFrameCache()
    {
        ulong currentFrame = Engine.GetProcessFrames();
        if (currentFrame == _cachedProcessFrame) return;

        _cachedProcessFrame = currentFrame;
        ResetFrameCacheFlags();
    }

    private static void ResetFrameCacheFlags()
    {
        _hasKeyboardAndActionCache = false;
        _hasFallbackKeyboardCache = false;
        _cachedFallbackGamepadDevice = -2;
        Array.Fill(CachedGamepadDeviceIds, -2);
    }

    private static bool IsMouseWheelButton(int buttonIndex) =>
        buttonIndex is (int)MouseButton.WheelUp or (int)MouseButton.WheelDown
            or (int)MouseButton.WheelLeft or (int)MouseButton.WheelRight;

    private static uint ReadFallbackMenuKeyboardBits()
    {
        var bits = 0u;
        foreach ((Key key, InputAction action) in FallbackMenuKeys)
            if (Godot.Input.IsPhysicalKeyPressed(key))
                bits |= InputFrame.GetBit(action);

        return bits;
    }

    private static uint ReadFallbackGamepadBits(int device)
    {
        var bits = 0u;
        for (var i = 0; i < DefaultGamepadButtons.Length; i++)
            if (Godot.Input.IsJoyButtonPressed(device, DefaultGamepadButtons[i]))
                bits |= InputFrame.GetBit((InputAction)i);

        return bits;
    }

    private static uint ReadGamepadBits(int gamepadIndex)
    {
        if (gamepadIndex == GamepadRegistry.NoGamepad) return 0u;

        ReadOnlySpan<InputBinding> cells = GamepadRegistry.GetTableForSlot(gamepadIndex).AsSpan();
        var bits = 0u;
        for (var i = 0; i < cells.Length; i++)
        {
            InputBinding binding = cells[i];
            if (binding.IsEmpty || !IsGamepadBindingHeld(gamepadIndex, binding)) continue;
            bits |= 1u << (i / InputBindingTable.SlotsPerAction);
        }

        return bits;
    }

    private static uint ReadKeyboardBits()
    {
        ReadOnlySpan<InputBinding> cells = Settings.Controls.Keyboard.AsSpan();
        var bits = 0u;
        for (var i = 0; i < cells.Length; i++)
        {
            InputBinding binding = cells[i];
            if (binding.Kind == InputBindingKind.Key && Godot.Input.IsPhysicalKeyPressed((Key)binding.Code))
                bits |= 1u << (i / InputBindingTable.SlotsPerAction);
        }

        return bits;
    }

    private static uint ReadActionBits()
    {
        var bits = 0u;
        uint wheelMask = _mouseWheelActionMask;
        float left = ReadActionStrengthWithWheel(InputAction.Left, wheelMask);
        float right = ReadActionStrengthWithWheel(InputAction.Right, wheelMask);
        float up = ReadActionStrengthWithWheel(InputAction.Up, wheelMask);
        float down = ReadActionStrengthWithWheel(InputAction.Down, wheelMask);

        float horizontal = right - left;
        float vertical = down - up;
        float absX = MathF.Abs(horizontal);
        float absY = MathF.Abs(vertical);

        if (absX > 0f || absY > 0f)
        {
            if (absX >= absY)
            {
                bits |= InputFrame.GetBit(horizontal > 0f ? InputAction.Right : InputAction.Left);
                if (absY >= absX * DirectionalDiagonalRatio)
                    bits |= InputFrame.GetBit(vertical > 0f ? InputAction.Down : InputAction.Up);
            }
            else
            {
                bits |= InputFrame.GetBit(vertical > 0f ? InputAction.Down : InputAction.Up);
                if (absX >= absY * DirectionalDiagonalRatio)
                    bits |= InputFrame.GetBit(horizontal > 0f ? InputAction.Right : InputAction.Left);
            }
        }

        for (var i = (int)InputAction.Action1; i < ActionNameTable.Length; i++)
        {
            StringName actionName = ActionNameTable[i];
            if (Godot.Input.IsActionPressed(actionName) ||
                ((wheelMask & (1u << i)) != 0 && Godot.Input.IsActionJustPressed(actionName)))
                bits |= InputFrame.GetBit((InputAction)i);
        }

        return bits;
    }

    private static float ReadActionStrengthWithWheel(InputAction action, uint wheelMask)
    {
        StringName actionName = ActionNameTable[(int)action];
        float strength = Godot.Input.GetActionStrength(actionName);
        if (strength == 0f &&
            (wheelMask & InputFrame.GetBit(action)) != 0 &&
            Godot.Input.IsActionJustPressed(actionName)) return 1f;

        return strength;
    }

    private static bool IsGamepadBindingHeld(int device, InputBinding binding) => binding.Kind switch
    {
        InputBindingKind.GamepadButton => Godot.Input.IsJoyButtonPressed(device, (JoyButton)binding.Code),
        InputBindingKind.GamepadAxisNegative =>
            Godot.Input.GetJoyAxis(device, (JoyAxis)binding.Code) < -InputSystem.AxisDeadzone,
        InputBindingKind.GamepadAxisPositive =>
            Godot.Input.GetJoyAxis(device, (JoyAxis)binding.Code) > InputSystem.AxisDeadzone,
        _ => false
    };
}
