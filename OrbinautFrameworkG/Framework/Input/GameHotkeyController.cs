using Framework.Network;
using Framework.Rooms.StageDirectors;
using Framework.Window;
using Godot;

namespace Framework.Input;

/// <summary>
///     Manages window-scaling, fullscreen, speed-control, and debug/navigation hotkeys.
/// </summary>
public sealed class GameHotkeyController
{
    private const int F1Index = 0;
    private const int F2Index = 1;
    private const int F3Index = 2;
    private const int F4Index = 3;
    private const int F5Index = 4;
    private const int F6Index = 5;
    private const int F7Index = 6;
    private const int F11Index = 7;
    private const int EscapeIndex = 8;
    private const int NonScaleKeyStartIndex = F5Index;

    private static readonly StringName ActionDebugCollision = "debug_collision";
    private static readonly StringName ActionToggleFullscreen = "ui_toggle_fullscreen";

    private static readonly Key[] EdgeKeys =
    [
        Key.F1, Key.F2, Key.F3, Key.F4, Key.F5, Key.F6, Key.F7, Key.F11, Key.Escape
    ];

    private readonly bool[] _previousEdgeStates = new bool[EdgeKeys.Length];
    private bool _actionsEnsured;
    private ulong _lastUpdateProcessFrame = ulong.MaxValue;
    private bool _previousFullscreen;
    private bool _previousShift;

    /// <summary>
    ///     Suppresses global hotkeys when <see langword="true" /> (for example during key capture).
    /// </summary>
    public bool SuppressHotkeys { get; set; }

    /// <summary>
    ///     Registers required input actions in Godot's <see cref="InputMap" /> if they are missing.
    /// </summary>
    public void EnsureInputActions()
    {
        if (_actionsEnsured) return;

        EnsureDebugInputAction();
        _actionsEnsured = true;
    }

    /// <summary>
    ///     Synchronises cached previous-frame key states with current hardware input.
    /// </summary>
    public void SyncState()
    {
        _lastUpdateProcessFrame = ulong.MaxValue;
        _previousShift = Godot.Input.IsActionPressed(ActionDebugCollision);
        _previousFullscreen = Godot.Input.IsActionPressed(ActionToggleFullscreen);
        for (var i = 0; i < EdgeKeys.Length; i++)
            _previousEdgeStates[i] = Godot.Input.IsKeyPressed(EdgeKeys[i]);
    }

    /// <summary>
    ///     Polls hotkeys and dispatches window, speed, debug, and navigation commands.
    /// </summary>
    public void Update(Game game)
    {
        EnsureInputActions();

        if (SuppressHotkeys)
        {
            SyncState();
            return;
        }

        if (ShouldSkipCachedFrame()) return;

        HandleScaleHotkeys();

        if (LanSession.IsActive)
        {
            if (game.GameSpeed != Game.GameSpeedDefault)
                game.SetGameSpeed(Game.GameSpeedDefault);
            SyncNonScaleState();
            return;
        }

        HandleGameplayHotkeys(game);
    }

    /// <summary>
    ///     Polls Start-button pause input across local or connected LAN player slots.
    /// </summary>
    public static void PollPauseInput(Game game)
    {
        if (!game.CanPause) return;

        var startPressed = false;
        if (LanSession.IsActive)
            for (var p = 0; p < LanSession.MaxPlayers; p++)
            {
                if (!LanSession.IsSlotConnected(p) ||
                    !game.Input.CheckPressed(p).IsPressed(InputAction.Start)) continue;
                startPressed = true;
                break;
            }
        else
            startPressed = game.Input.CheckPressed(0).IsPressed(InputAction.Start);

        if (startPressed)
            game.TryPause();
    }

    private bool ShouldSkipCachedFrame()
    {
        if (!HardwareInputReader.AllowRenderFrameCache) return false;

        ulong currentFrame = Engine.GetProcessFrames();
        if (currentFrame == _lastUpdateProcessFrame) return true;
        _lastUpdateProcessFrame = currentFrame;
        return false;
    }

    private void HandleScaleHotkeys()
    {
        if (PollEdge(F1Index)) WindowManager.SetMinScale();
        if (PollEdge(F2Index)) WindowManager.DecreaseScale();
        if (PollEdge(F3Index)) WindowManager.IncreaseScale();
        if (PollEdge(F4Index)) WindowManager.SetMaxScale();
    }

    private void HandleGameplayHotkeys(Game game)
    {
        bool f5Pressed = PollEdge(F5Index);
        bool f6Pressed = PollEdge(F6Index);
        bool f7Pressed = PollEdge(F7Index);
        bool f11Pressed = PollEdge(F11Index);
        bool escapePressed = PollEdge(EscapeIndex);

        bool fullscreenNow = Godot.Input.IsActionPressed(ActionToggleFullscreen);
        bool toggleFullscreen = f11Pressed || (fullscreenNow && !_previousFullscreen);
        _previousFullscreen = fullscreenNow;
        if (toggleFullscreen)
            WindowManager.ToggleFullscreen();

        bool shiftNow = Godot.Input.IsActionPressed(ActionDebugCollision);
        bool shiftPressed = shiftNow && !_previousShift;
        _previousShift = shiftNow;

        if (!game.DevMode)
        {
            if (game.GameSpeed != Game.GameSpeedDefault)
                game.SetGameSpeed(Game.GameSpeedDefault);
            return;
        }

        UpdateGameSpeed(game);

        if (shiftPressed)
            game.ToggleDebugCollision();

        if (f5Pressed)
        {
            if (StageDirector.Current is not null)
                game.ClearLevelDataAll();
            game.RestartRoom();
        }
        else if (f6Pressed)
        {
            game.RestartGame();
        }
        else if (f7Pressed)
        {
            game.GoToLevelSelect();
        }
        else if (escapePressed)
        {
            game.GoToDevMenu();
        }
    }

    private bool PollEdge(int index)
    {
        bool pressed = Godot.Input.IsKeyPressed(EdgeKeys[index]);
        bool triggered = pressed && !_previousEdgeStates[index];
        _previousEdgeStates[index] = pressed;
        return triggered;
    }

    private void SyncNonScaleState()
    {
        _previousFullscreen = Godot.Input.IsActionPressed(ActionToggleFullscreen);
        _previousShift = Godot.Input.IsActionPressed(ActionDebugCollision);
        for (int i = NonScaleKeyStartIndex; i < EdgeKeys.Length; i++)
            _previousEdgeStates[i] = Godot.Input.IsKeyPressed(EdgeKeys[i]);
    }

    private static void UpdateGameSpeed(Game game)
    {
        bool fastHeld = Godot.Input.IsKeyPressed(Key.Pageup);
        bool slowHeld = Godot.Input.IsKeyPressed(Key.Pagedown);
        int targetSpeed = slowHeld
            ? Game.GameSpeedSlow
            : fastHeld
                ? Game.GameSpeedFast
                : Game.GameSpeedDefault;

        if (game.GameSpeed != targetSpeed)
            game.SetGameSpeed(targetSpeed);
    }

    private static void EnsureDebugInputAction()
    {
        if (InputMap.HasAction(ActionDebugCollision)) return;

        InputMap.AddAction(ActionDebugCollision);
        InputMap.ActionAddEvent(ActionDebugCollision, new InputEventKey
        {
            PhysicalKeycode = Key.Shift,
            Location = KeyLocation.Right
        });
    }
}
