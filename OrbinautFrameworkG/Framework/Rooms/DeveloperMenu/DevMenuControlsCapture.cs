using System.Globalization;
using Framework.Input;
using Godot;

namespace Framework.Rooms.DeveloperMenu;

/// <summary>
///     Manages raw hardware input polling capture, listen countdown timers, and axis thresholds for controls binding.
/// </summary>
public static class DevMenuControlsCapture
{
    private const int ListenTimeoutSeconds = 5;
    private const int BaseTicksPerSecond = 60;
    private const int ListenTimeoutTicks = ListenTimeoutSeconds * BaseTicksPerSecond;
    private const int ListenArmDelayTicks = 1;
    private const int PostCaptureCooldownTicks = 2;
    private const int TrackedAxisCount = (int)JoyAxis.Max;
    private const int TrackedGamepadButtonCount = 36;
    private const int TrackedMouseButtonCount = 20;
    private const float AxisCaptureThreshold = 0.6f;
    private const string MouseCaptureActionPrefix = "__devmenu_mouse_capture_";

    private static readonly Key[] CaptureKeys = BuildCaptureKeys();
    private static readonly bool[] PreviousKeyStates = new bool[CaptureKeys.Length];
    private static readonly float[] InitialAxisValues = new float[TrackedAxisCount];
    private static readonly bool[] PreviousGamepadButtons = new bool[TrackedGamepadButtonCount];
    private static readonly StringName[] MouseCaptureActionNames = BuildMouseCaptureActionNames();
    private static readonly bool[] PreviousMouseButtons = new bool[TrackedMouseButtonCount];

    private static bool _previousEscapeState;
    private static bool _mouseActionsRegistered;
    private static int _listenTicksRemaining;
    private static int _listenArmDelayTicks;
    private static int _postCaptureCooldownTicks;

    /// <summary>
    ///     Gets the whole seconds remaining in the current listen window, rounded up with a minimum of 1.
    /// </summary>
    public static int ListeningSecondsLeft =>
        Math.Max(1, (_listenTicksRemaining + BaseTicksPerSecond - 1) / BaseTicksPerSecond);

    /// <summary>
    ///     Gets a value indicating whether input capture is still waiting for the initial arm delay to expire.
    /// </summary>
    public static bool IsArmDelayActive => _listenArmDelayTicks > 0;

    /// <summary>
    ///     Resets all listen and cooldown timers and removes any temporary capture actions.
    /// </summary>
    public static void Reset()
    {
        _listenTicksRemaining = 0;
        _listenArmDelayTicks = 0;
        _postCaptureCooldownTicks = 0;
        UnregisterMouseCaptureActions();
    }

    /// <summary>
    ///     Starts a new capture window and hardware state snapshot for <paramref name="page" />.
    /// </summary>
    public static void Start(DevMenuControlsPage page)
    {
        _listenTicksRemaining = ListenTimeoutTicks;
        _listenArmDelayTicks = ListenArmDelayTicks;
        _previousEscapeState = Godot.Input.IsPhysicalKeyPressed(Key.Escape);

        switch (page.DeviceKind)
        {
            case DevMenuControlsDeviceKind.Keyboard:
                UnregisterMouseCaptureActions();
                CaptureInitialKeyStates();
                break;
            case DevMenuControlsDeviceKind.Mouse:
                RegisterMouseCaptureActions();
                CaptureInitialMouseStates();
                break;
            case DevMenuControlsDeviceKind.Gamepad:
                UnregisterMouseCaptureActions();
                CaptureInitialGamepadStates(page.DeviceIndex);
                break;
        }
    }

    /// <summary>
    ///     Stops an active capture window and optionally starts the post-capture input cooldown.
    /// </summary>
    public static void Stop(bool applyPostCaptureCooldown = true)
    {
        _listenTicksRemaining = 0;
        _listenArmDelayTicks = 0;
        _postCaptureCooldownTicks = applyPostCaptureCooldown ? PostCaptureCooldownTicks : 0;
        UnregisterMouseCaptureActions();
    }

    /// <summary>
    ///     Consumes one post-capture cooldown tick if active.
    /// </summary>
    public static bool ConsumeCooldownTick()
    {
        if (_postCaptureCooldownTicks <= 0) return false;
        _postCaptureCooldownTicks--;
        return true;
    }

    /// <summary>
    ///     Advances capture timers by one frame and reports whether the listen window timed out.
    /// </summary>
    public static bool AdvanceListenTick(bool advanceBaseStep, out bool secondsChanged)
    {
        if (_listenArmDelayTicks > 0)
            _listenArmDelayTicks--;

        if (!advanceBaseStep)
        {
            secondsChanged = false;
            return false;
        }

        int previousSeconds = ListeningSecondsLeft;
        _listenTicksRemaining--;
        secondsChanged = ListeningSecondsLeft != previousSeconds;
        return _listenTicksRemaining <= 0;
    }

    /// <summary>
    ///     Polls hardware input devices for <paramref name="page" /> to detect a new binding or Escape cancel.
    /// </summary>
    public static bool PollBinding(DevMenuControlsPage page, out InputBinding binding, out bool cancelled)
    {
        binding = InputBinding.None;
        bool escapePressed = Godot.Input.IsPhysicalKeyPressed(Key.Escape);
        cancelled = escapePressed && !_previousEscapeState;
        _previousEscapeState = escapePressed;
        if (cancelled) return false;

        return page.DeviceKind switch
        {
            DevMenuControlsDeviceKind.Keyboard => PollKeyboard(out binding),
            DevMenuControlsDeviceKind.Mouse => PollMouse(out binding),
            DevMenuControlsDeviceKind.Gamepad => PollGamepad(page.DeviceIndex, out binding),
            _ => false
        };
    }

    private static bool PollKeyboard(out InputBinding binding)
    {
        binding = InputBinding.None;
        for (var i = 0; i < CaptureKeys.Length; i++)
        {
            Key key = CaptureKeys[i];
            bool pressed = Godot.Input.IsPhysicalKeyPressed(key);
            bool newlyPressed = pressed && !PreviousKeyStates[i];
            PreviousKeyStates[i] = pressed;
            if (!newlyPressed) continue;

            var candidate = InputBinding.FromKey(key);
            if (candidate.IsEmpty) continue;

            binding = candidate;
            return true;
        }

        return false;
    }

    private static bool PollMouse(out InputBinding binding)
    {
        binding = InputBinding.None;
        if (!_mouseActionsRegistered) return false;

        for (var i = 0; i < TrackedMouseButtonCount; i++)
        {
            StringName actionName = MouseCaptureActionNames[i];
            bool pressed = Godot.Input.IsActionPressed(actionName);
            bool triggered = Godot.Input.IsActionJustPressed(actionName) || (pressed && !PreviousMouseButtons[i]);
            PreviousMouseButtons[i] = pressed;
            if (!triggered) continue;

            var candidate = InputBinding.FromMouseButton(i + 1);
            if (candidate.IsEmpty) continue;

            binding = candidate;
            return true;
        }

        return false;
    }

    private static bool PollGamepad(int deviceIndex, out InputBinding binding)
    {
        binding = InputBinding.None;
        if (deviceIndex < 0) return false;

        for (var button = 0; button < TrackedGamepadButtonCount; button++)
        {
            bool pressed = Godot.Input.IsJoyButtonPressed(deviceIndex, (JoyButton)button);
            bool newlyPressed = pressed && !PreviousGamepadButtons[button];
            PreviousGamepadButtons[button] = pressed;
            if (!newlyPressed) continue;

            var candidate = InputBinding.FromGamepadButton(button);
            if (candidate.IsEmpty) continue;

            binding = candidate;
            return true;
        }

        for (var axis = 0; axis < TrackedAxisCount; axis++)
        {
            float value = Godot.Input.GetJoyAxis(deviceIndex, (JoyAxis)axis);
            if (MathF.Abs(value) < AxisCaptureThreshold)
            {
                InitialAxisValues[axis] = value;
                continue;
            }

            if (MathF.Abs(InitialAxisValues[axis]) >= AxisCaptureThreshold &&
                MathF.Sign(InitialAxisValues[axis]) == MathF.Sign(value))
                continue;

            var candidate = InputBinding.FromGamepadAxis(axis, value > 0f);
            if (candidate.IsEmpty) continue;

            binding = candidate;
            return true;
        }

        return false;
    }

    private static void CaptureInitialKeyStates()
    {
        for (var i = 0; i < CaptureKeys.Length; i++)
            PreviousKeyStates[i] = Godot.Input.IsPhysicalKeyPressed(CaptureKeys[i]);
    }

    private static void CaptureInitialMouseStates()
    {
        for (var i = 0; i < TrackedMouseButtonCount; i++)
            PreviousMouseButtons[i] = Godot.Input.IsActionPressed(MouseCaptureActionNames[i]);
    }

    private static void CaptureInitialGamepadStates(int deviceIndex)
    {
        for (var button = 0; button < TrackedGamepadButtonCount; button++)
            PreviousGamepadButtons[button] =
                deviceIndex >= 0 && Godot.Input.IsJoyButtonPressed(deviceIndex, (JoyButton)button);

        for (var axis = 0; axis < TrackedAxisCount; axis++)
            InitialAxisValues[axis] = deviceIndex >= 0 ? Godot.Input.GetJoyAxis(deviceIndex, (JoyAxis)axis) : 0f;
    }

    private static void RegisterMouseCaptureActions()
    {
        if (_mouseActionsRegistered) return;

        for (var i = 0; i < TrackedMouseButtonCount; i++)
        {
            StringName actionName = MouseCaptureActionNames[i];
            if (!InputMap.HasAction(actionName))
                InputMap.AddAction(actionName);
            else
                InputMap.ActionEraseEvents(actionName);

            InputMap.ActionAddEvent(actionName, new InputEventMouseButton
            {
                Device = (int)InputEvent.DeviceIdMouse,
                ButtonIndex = (MouseButton)(i + 1)
            });
        }

        _mouseActionsRegistered = true;
    }

    private static void UnregisterMouseCaptureActions()
    {
        if (!_mouseActionsRegistered) return;

        for (var i = 0; i < TrackedMouseButtonCount; i++)
        {
            StringName actionName = MouseCaptureActionNames[i];
            if (InputMap.HasAction(actionName))
                InputMap.EraseAction(actionName);
        }

        _mouseActionsRegistered = false;
    }

    private static Key[] BuildCaptureKeys()
    {
        Key[] allValues = Enum.GetValues<Key>();
        var seen = new HashSet<int>(allValues.Length);
        var keys = new List<Key>(allValues.Length);

        foreach (Key key in allValues)
        {
            if (key is Key.None or Key.Special or Key.Unknown or Key.Escape) continue;
            if (!seen.Add((int)key)) continue;
            keys.Add(key);
        }

        return [.. keys];
    }

    private static StringName[] BuildMouseCaptureActionNames()
    {
        var names = new StringName[TrackedMouseButtonCount];
        for (var i = 0; i < TrackedMouseButtonCount; i++)
            names[i] = MouseCaptureActionPrefix + (i + 1).ToString(CultureInfo.InvariantCulture);

        return names;
    }
}
