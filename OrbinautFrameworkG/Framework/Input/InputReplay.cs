namespace Framework.Input;

/// <summary>
///     Provides helpers for encoding recorded input histories into compact replay data.
/// </summary>
public static class InputReplay
{
    /// <summary>
    ///     Encodes input history into run-length playback data.
    ///     Each sub-array matches the <see cref="InputAction" /> order and holds frame counts between input state
    ///     changes: even indices represent released runs and odd indices represent pressed runs.
    /// </summary>
    public static int[][] Encode(ReadOnlySpan<InputFrame> history)
    {
        var result = new int[InputFrame.ActionCount][];

        for (var action = 0; action < InputFrame.ActionCount; action++)
            result[action] = EncodeAction(history, (InputAction)action);

        return result;
    }

    private static int[] EncodeAction(ReadOnlySpan<InputFrame> history, InputAction action)
    {
        var durations = new List<int>();
        var expectedState = false;
        var currentRun = 0;

        for (var i = 0; i < history.Length; i++)
        {
            bool isDown = history[i].IsDown(action);

            if (isDown == expectedState)
            {
                currentRun++;
            }
            else
            {
                AppendRun(durations, currentRun);
                expectedState = !expectedState;
                currentRun = 1;
            }
        }

        if (currentRun > 0 || durations.Count == 0)
            AppendRun(durations, currentRun);

        return [.. durations];
    }

    private static void AppendRun(List<int> durations, int currentRun) =>
        durations.Add(CalculateRunDuration(currentRun, durations.Count == 0));

    private static int CalculateRunDuration(int currentRun, bool isInitialRun) =>
        isInitialRun ? currentRun : Math.Max(0, currentRun - 1);
}
