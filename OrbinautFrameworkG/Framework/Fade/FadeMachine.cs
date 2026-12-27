using Framework.Core;
using Framework.Utilities;

namespace Framework.Fade;

public sealed class FadeMachine
{
    private const float FadeSteps = 21f;
    private const float StepValue = 1f / FadeSteps;
    private const float FastFadeMultiplier = 3f;
    private float _frequencyTarget;
    private int _frequencyTimer;

    private Func<bool>? _inAction;
    private Func<bool>? _outAction;
    private float _step;
    private GameState _targetGameState = GameState.StopAll;

    public FadeDirection Direction { get; private set; } = FadeDirection.None;
    public FadeType Type { get; private set; } = FadeType.None;
    public FadeState State { get; private set; } = FadeState.None;
    public float Timer { get; private set; } = 1f;

    /// <summary>
    ///     Configures and triggers a screen fade effect.
    /// </summary>
    /// <param name="direction">The direction of the fade (in or out).</param>
    /// <param name="type">The blending type of the fade effect.</param>
    /// <param name="speed">The speed at which the fade occurs.</param>
    /// <param name="frequency">The number of game steps between display updates (default is 1).</param>
    /// <param name="action">A callback function executed once per game step after the fade completes.</param>
    /// <param name="targetState">Game state to set during the fade (default is StopAll).</param>
    public void Perform(
        FadeDirection direction,
        FadeType type,
        float speed,
        float frequency = 1f,
        Func<bool>? action = null,
        GameState targetState = GameState.StopAll)
    {
        if (direction == FadeDirection.None)
        {
            Cancel();
            return;
        }

        _frequencyTimer = 0;
        _frequencyTarget = frequency;
        Type = type;
        _step = CalculateStep(type, speed, frequency);
        Direction = direction;
        _targetGameState = targetState;

        bool isFadeIn = direction == FadeDirection.In;
        bool isInstant = _step == 0f;

        float endTimer = isFadeIn ? 1f : 0f;
        Timer = isInstant ? endTimer : 1f - endTimer;
        if (isInstant && !isFadeIn)
            State = FadeState.PlainColour;

        if (isFadeIn)
            _inAction = action;
        else
            _outAction = action;

        Game.Current.SetState(targetState);
    }

    /// <summary>
    ///     Triggers a black fade effect.
    /// </summary>
    public void PerformBlack(
        FadeDirection direction,
        float stepDuration,
        Func<bool>? action = null,
        GameState targetState = GameState.StopAll) =>
        PerformPreset(direction, FadeType.BlackSync, FadeType.BlackOrder, stepDuration, action, targetState);

    /// <summary>
    ///     Triggers a white fade effect.
    /// </summary>
    public void PerformWhite(
        FadeDirection direction,
        float stepDuration,
        Func<bool>? action = null,
        GameState targetState = GameState.StopAll) =>
        PerformPreset(direction, FadeType.WhiteOrder, FadeType.WhiteSync, stepDuration, action, targetState);

    /// <summary>
    ///     Triggers a dull fade effect.
    /// </summary>
    public void PerformDull(
        FadeDirection direction,
        float stepDuration,
        Func<bool>? action = null,
        GameState targetState = GameState.StopAll) =>
        PerformPreset(direction, FadeType.DullSync, FadeType.DullOrder, stepDuration, action, targetState);

    /// <summary>
    ///     Triggers a flash fade effect.
    /// </summary>
    public void PerformFlash(
        FadeDirection direction,
        float stepDuration,
        Func<bool>? action = null,
        GameState targetState = GameState.StopAll) =>
        PerformPreset(direction, FadeType.FlashOrder, FadeType.FlashSync, stepDuration, action, targetState);

    /// <summary>
    ///     Cancels any active fade effect and resets the fade state.
    /// </summary>
    public void Cancel()
    {
        _inAction = null;
        _outAction = null;
        Direction = FadeDirection.None;
        Type = FadeType.None;
        State = FadeState.None;
        Timer = 1f;
        _targetGameState = GameState.Normal;
        if (Game.HasCurrent)
            Game.Current.SetState(GameState.Normal);
    }

    public void Update(Game game)
    {
        if (Direction != FadeDirection.None)
        {
            UpdateTimer(game);
            return;
        }

        switch (Timer)
        {
            case >= 1f:
                if (State != FadeState.None || _inAction is not null)
                    FinishFadeIn(game);
                break;

            case <= 0f:
                if (State != FadeState.PlainColour || _outAction is not null)
                    FinishFadeOut();
                break;
        }
    }

    private void PerformPreset(
        FadeDirection direction,
        FadeType inType,
        FadeType outType,
        float stepDuration,
        Func<bool>? action,
        GameState targetState)
    {
        FadeType type = direction == FadeDirection.In ? inType : outType;
        float speed = stepDuration > 0f ? 1f / stepDuration : 0f;
        Perform(direction, type, speed, stepDuration, action, targetState);
    }

    private static float CalculateStep(FadeType type, float speed, float frequency)
    {
        if (speed != 0f)
            speed = MathG.Clamp01(speed * frequency * StepValue);

        if (type is FadeType.DullOrder or FadeType.DullSync or FadeType.FlashOrder or FadeType.FlashSync)
            speed *= FastFadeMultiplier;

        return speed;
    }

    private void UpdateTimer(Game game)
    {
        if (++_frequencyTimer >= _frequencyTarget)
            AdvanceTimer();

        if (State != FadeState.Active)
            game.SetState(_targetGameState);

        State = FadeState.Active;
    }

    private void AdvanceTimer()
    {
        Timer = Direction == FadeDirection.In
            ? MathF.Min(Timer + _step, 1f)
            : MathF.Max(0f, Timer - _step);
        _frequencyTimer = 0;

        if (Timer is 0f or 1f)
            Direction = FadeDirection.None;
    }

    private void FinishFadeIn(Game game)
    {
        if (State != FadeState.None)
            game.SetState(GameState.Normal);

        State = FadeState.None;
        RunCompletionAction(ref _inAction);
    }

    private void FinishFadeOut()
    {
        State = FadeState.PlainColour;
        RunCompletionAction(ref _outAction);
    }

    private static void RunCompletionAction(ref Func<bool>? slot)
    {
        Func<bool>? action = slot;
        if (action is null || !action()) return;

        if (slot == action)
            slot = null;
    }
}
