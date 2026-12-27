using Framework.Utilities;
using Godot;

namespace Framework.Input;

/// <summary>
///     Circular on-screen touch button that triggers a configured <see cref="InputAction" />.
/// </summary>
[Tool]
public sealed partial class VirtualButton : Control
{
    private const int ArcPointCount = 32;
    private const float DefaultRadius = 24f;
    private const float PressedLightenAmount = 0.35f;
    private const float BorderWidth = 2f;
    private const float LabelFontSizeRatio = 0.9f;
    private const float LabelVerticalOffsetRatio = 0.35f;
    private const float UnlimitedTextWidth = -1f;
    private const float PauseBarWidthRatio = 0.26f;
    private const float PauseBarHeightRatio = 0.86f;
    private const float PauseBarGapRatio = 0.24f;
    private const float PlayIconRadiusRatio = 0.52f;
    private const float EquilateralHalfHeightFactor = 0.8660254f;

    private static readonly Color BorderColor = new(1f, 1f, 1f, 0.6f);
    private static ImageTexture? _hitTexture;

    private readonly Vector2[] _playTrianglePoints = new Vector2[3];
    private InputAction _action = InputAction.Action1;
    private Color _color = Colors.White;
    private VirtualButtonIcon _icon;
    private bool _isPressed;
    private string _label = string.Empty;
    private float _radius = DefaultRadius;
    private TouchScreenButton? _touchButton;

    /// <summary>
    ///     Logical action triggered when this button is pressed.
    /// </summary>
    [Export]
    public InputAction Action
    {
        get => _action;
        set
        {
            if (_action == value) return;
            if (_isPressed)
                Reset();
            _action = value;
        }
    }

    /// <summary>
    ///     Built-in vector icon drawn at the centre of the button instead of <see cref="Label" />.
    /// </summary>
    [Export]
    public VirtualButtonIcon Icon
    {
        get => _icon;
        set
        {
            if (_icon == value) return;
            _icon = value;
            QueueRedraw();
        }
    }

    /// <summary>
    ///     Text label drawn at the centre of the button.
    /// </summary>
    [Export]
    public string Label
    {
        get => _label;
        set
        {
            _label = value;
            QueueRedraw();
        }
    }

    /// <summary>
    ///     Visual radius of the circular button in pixels.
    /// </summary>
    [Export]
    public float Radius
    {
        get => _radius;
        set
        {
            _radius = value;
            QueueRedraw();
        }
    }

    /// <summary>
    ///     Base fill colour of the button when not pressed.
    /// </summary>
    [Export]
    public Color Color
    {
        get => _color;
        set
        {
            _color = value;
            QueueRedraw();
        }
    }

    public override void _Ready()
    {
        if (EngineState.IsEditor) return;

        _touchButton = new TouchScreenButton
        {
            Name = "TouchButton",
            TextureNormal = GetHitTexture(),
            PassbyPress = false,
            VisibilityMode = TouchScreenButton.VisibilityModeEnum.Always,
            Position = Vector2.Zero,
            Scale = Size
        };
        _touchButton.Pressed += OnTouchPressed;
        _touchButton.Released += OnTouchReleased;
        AddChild(_touchButton);
    }

    public override void _ExitTree()
    {
        if (_touchButton is not null)
        {
            _touchButton.Pressed -= OnTouchPressed;
            _touchButton.Released -= OnTouchReleased;
        }

        Reset();
    }

    public override void _Notification(int what)
    {
        if (EngineState.IsEditor) return;

        if (what == NotificationResized)
        {
            if (_touchButton is not null)
                _touchButton.Scale = Size;
            return;
        }

        if (what == NotificationExitTree || (what == NotificationVisibilityChanged && !IsVisibleInTree()))
            Reset();
    }

    public override void _Draw()
    {
        Vector2 center = Size * 0.5f;
        Color fill = _isPressed ? _color.Lightened(PressedLightenAmount) : _color;
        Color border = _isPressed ? Colors.White : BorderColor;

        DrawCircle(center, _radius, fill);
        DrawArc(center, _radius, 0f, Mathf.Tau, ArcPointCount, border, BorderWidth, true);

        switch (_icon)
        {
            case VirtualButtonIcon.Pause:
                DrawPauseIcon(center);
                return;
            case VirtualButtonIcon.Play:
                DrawPlayIcon(center);
                return;
        }

        if (string.IsNullOrEmpty(_label)) return;

        Font? font = GetThemeDefaultFont();
        if (font is null) return;

        int fontSize = Math.Max(1, (int)(_radius * LabelFontSizeRatio));
        Vector2 stringSize = font.GetStringSize(_label, HorizontalAlignment.Center, UnlimitedTextWidth, fontSize);
        Vector2 textPosition = center - new Vector2(stringSize.X * 0.5f, -fontSize * LabelVerticalOffsetRatio);
        DrawString(
            font, textPosition, _label, HorizontalAlignment.Center, UnlimitedTextWidth, fontSize, Colors.White);
    }

    /// <summary>
    ///     Clears any active touch capture and releases the associated input action if held.
    /// </summary>
    public void Reset()
    {
        if (!_isPressed) return;

        _isPressed = false;
        StringName actionName = InputSystem.GetActionName(_action);
        if (Godot.Input.IsActionPressed(actionName))
            Godot.Input.ActionRelease(actionName);

        QueueRedraw();
    }

    private static ImageTexture GetHitTexture() =>
        _hitTexture ??= ImageTexture.CreateFromImage(Image.CreateEmpty(1, 1, false, Image.Format.Rgba8));

    private void OnTouchPressed()
    {
        if (_isPressed) return;
        _isPressed = true;
        Godot.Input.ActionPress(InputSystem.GetActionName(_action));
        QueueRedraw();
    }

    private void OnTouchReleased() => Reset();

    private void DrawPauseIcon(Vector2 center)
    {
        float barWidth = _radius * PauseBarWidthRatio;
        float barHeight = _radius * PauseBarHeightRatio;
        float barGap = _radius * PauseBarGapRatio;
        float top = center.Y - barHeight * 0.5f;
        float halfGap = barGap * 0.5f;

        DrawRect(new Rect2(center.X - halfGap - barWidth, top, barWidth, barHeight), Colors.White);
        DrawRect(new Rect2(center.X + halfGap, top, barWidth, barHeight), Colors.White);
    }

    private void DrawPlayIcon(Vector2 center)
    {
        float iconRadius = _radius * PlayIconRadiusRatio;
        float leftX = center.X - iconRadius * 0.5f;
        float halfHeight = iconRadius * EquilateralHalfHeightFactor;

        _playTrianglePoints[0] = new Vector2(center.X + iconRadius, center.Y);
        _playTrianglePoints[1] = new Vector2(leftX, center.Y + halfHeight);
        _playTrianglePoints[2] = new Vector2(leftX, center.Y - halfHeight);
        DrawColoredPolygon(_playTrianglePoints, Colors.White);
    }
}
