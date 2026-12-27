using Framework.Save;
using Framework.Utilities;
using Framework.Window;
using Godot;

namespace Framework.Input;

/// <summary>
///     Manages the on-screen touch controls overlay and updates visibility from platform and gamepad state.
/// </summary>
public sealed partial class VirtualControls : CanvasLayer
{
    private const float VisualJoystickDiameter = 84f;
    private const float VisualJoystickRadius = VisualJoystickDiameter * 0.5f;

    private static readonly StringName PanelStyleName = "panel";

    [Export] private VirtualButton[] _buttons = [];
    [Export] private VirtualButton _startButton = null!;
    [Export] private VirtualJoystick? _joystick;
    [Export] private Panel? _joystickBase;
    [Export] private StyleBox? _joystickBaseNormalStyle;
    [Export] private StyleBox? _joystickBasePressedStyle;
    [Export] private Control? _touchRoot;

    /// <summary>
    ///     Forces touch controls to be shown on non-mobile devices when <see langword="true" />.
    /// </summary>
    public static bool ForceEnabled
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            ForceEnabledChanged?.Invoke();
        }
    }

    /// <summary>
    ///     Whether touch controls are available on the current device or forced on.
    /// </summary>
    public static bool IsTouchAvailable =>
        ForceEnabled || PlatformInfo.IsMobilePlatform || DisplayServer.IsTouchscreenAvailable();

    public override void _EnterTree()
    {
        InputSystem.GamepadConnectionChanged += UpdateVisibility;
        ForceEnabledChanged += UpdateVisibility;
        Settings.TouchControlsOpacityChanged += UpdateOpacity;
        WindowManager.SafeAreaChanged += ApplySafeArea;
        WindowManager.ResolutionChanged += ApplySafeArea;

        if (_joystick is null) return;
        _joystick.Resized += UpdateJoystickLayout;
        _joystick.Pressed += OnJoystickPressed;
        _joystick.Released += OnJoystickReleased;
        _joystick.Tapped += OnJoystickTapped;
    }

    public override void _Ready()
    {
        UpdateVisibility();
        UpdateOpacity();
        UpdateStartButtonIcon();
        ApplySafeArea();
        UpdateJoystickLayout();
        SetJoystickBasePressed(false);
    }

    public override void _Process(double delta) => UpdateStartButtonIcon();

    public override void _ExitTree()
    {
        InputSystem.GamepadConnectionChanged -= UpdateVisibility;
        ForceEnabledChanged -= UpdateVisibility;
        Settings.TouchControlsOpacityChanged -= UpdateOpacity;
        WindowManager.SafeAreaChanged -= ApplySafeArea;
        WindowManager.ResolutionChanged -= ApplySafeArea;

        if (_joystick is not null)
        {
            _joystick.Resized -= UpdateJoystickLayout;
            _joystick.Pressed -= OnJoystickPressed;
            _joystick.Released -= OnJoystickReleased;
            _joystick.Tapped -= OnJoystickTapped;
        }

        ReleaseAllActions();
    }

    private void ApplySafeArea()
    {
        if (_touchRoot is null) return;

        SafeAreaInsets insets = WindowManager.SafeAreaInsets;
        _touchRoot.OffsetLeft = insets.Left;
        _touchRoot.OffsetTop = insets.Top;
        _touchRoot.OffsetRight = -insets.Right;
        _touchRoot.OffsetBottom = -insets.Bottom;
    }

    private void UpdateVisibility()
    {
        bool targetVisible = ShouldBeVisible();
        SetProcess(targetVisible);
        if (Visible == targetVisible) return;

        Visible = targetVisible;
        if (!targetVisible)
            ReleaseAllActions();
    }

    private void UpdateOpacity() =>
        _touchRoot?.Modulate = new Color(1f, 1f, 1f, Settings.TouchControlsOpacity);

    private void UpdateStartButtonIcon() =>
        _startButton.Icon = Game.HasCurrent && Game.Current.CanPause
            ? VirtualButtonIcon.Pause
            : VirtualButtonIcon.Play;

    private static bool ShouldBeVisible() =>
        ForceEnabled || (IsTouchAvailable && !InputSystem.HasConnectedGamepad());

    private void UpdateJoystickLayout()
    {
        if (_joystick is null) return;

        Vector2 stickAreaSize = _joystick.Size;
        if (stickAreaSize.X <= 0f || stickAreaSize.Y <= 0f) return;

        Vector2 center = stickAreaSize * _joystick.InitialOffsetRatio;
        float radiusToMidline = MathF.Max(VisualJoystickRadius, stickAreaSize.X - center.X);

        _joystick.JoystickSize = radiusToMidline * 2f;
        _joystick.ClampzoneRatio = VisualJoystickRadius / radiusToMidline;

        if (_joystickBase is null) return;
        _joystickBase.Position = _joystick.Position + center - new Vector2(VisualJoystickRadius, VisualJoystickRadius);
        _joystickBase.Size = new Vector2(VisualJoystickDiameter, VisualJoystickDiameter);
    }

    private void OnJoystickPressed() => SetJoystickBasePressed(true);

    private void OnJoystickReleased(Vector2 _) => SetJoystickBasePressed(false);

    private void OnJoystickTapped() => SetJoystickBasePressed(false);

    private void SetJoystickBasePressed(bool pressed)
    {
        if (_joystickBase is null) return;

        StyleBox? style = pressed ? _joystickBasePressedStyle : _joystickBaseNormalStyle;
        if (style is not null)
            _joystickBase.AddThemeStyleboxOverride(PanelStyleName, style);
    }

    private void ReleaseAllActions()
    {
        SetJoystickBasePressed(false);

        foreach (VirtualButton button in _buttons)
            button.Reset();

        foreach (StringName action in InputSystem.ActionNames)
            if (Godot.Input.IsActionPressed(action))
                Godot.Input.ActionRelease(action);
    }

    private static event Action? ForceEnabledChanged;
}
