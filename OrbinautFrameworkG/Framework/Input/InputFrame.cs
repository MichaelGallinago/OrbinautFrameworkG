using System.Runtime.CompilerServices;

namespace Framework.Input;

/// <summary>
///     Bitmask snapshot of held and newly pressed input actions for a single simulation step.
/// </summary>
/// <param name="down">Bitmask of actions currently held down.</param>
/// <param name="press">Bitmask of actions newly pressed on this step.</param>
[method: MethodImpl(MethodImplOptions.AggressiveInlining)]
public readonly struct InputFrame(uint down, uint press) : IEquatable<InputFrame>
{
    public const int ActionCount = 8;

    public readonly uint Down = down;
    public readonly uint Press = press;

    /// <summary>
    ///     Returns the single-bit mask corresponding to <paramref name="action" />.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static uint GetBit(InputAction action) => 1u << (int)action;

    /// <summary>
    ///     Determines whether <paramref name="action" /> is held down in this frame.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool IsDown(InputAction action) => (Down & GetBit(action)) != 0;

    /// <summary>
    ///     Determines whether <paramref name="action" /> was newly pressed in this frame.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool IsPressed(InputAction action) => (Press & GetBit(action)) != 0;

    /// <summary>
    ///     Creates an <see cref="InputFrame" /> with only held-down bits set.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static InputFrame FromDown(uint down) => new(down, 0);

    /// <summary>
    ///     Creates an <see cref="InputFrame" /> with only newly-pressed bits set.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static InputFrame FromPress(uint press) => new(0, press);

    /// <summary>
    ///     Returns a copy of <paramref name="frame" /> with <see cref="Down" /> replaced by <paramref name="down" />.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static InputFrame WithDown(InputFrame frame, uint down) => new(down, frame.Press);

    /// <summary>
    ///     Returns a copy of <paramref name="frame" /> with <see cref="Press" /> replaced by <paramref name="press" />.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static InputFrame WithPress(InputFrame frame, uint press) => new(frame.Down, press);

    /// <summary>
    ///     Clears opposing horizontal and vertical direction bits when both directions are active simultaneously.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static uint CancelOpposites(uint bits)
    {
        const uint horizontal = (1u << (int)InputAction.Left) | (1u << (int)InputAction.Right);
        const uint vertical = (1u << (int)InputAction.Up) | (1u << (int)InputAction.Down);

        if ((bits & horizontal) == horizontal)
            bits &= ~horizontal;

        if ((bits & vertical) == vertical)
            bits &= ~vertical;

        return bits;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool Equals(InputFrame other) => Down == other.Down && Press == other.Press;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public override bool Equals(object? obj) => obj is InputFrame other && Equals(other);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public override int GetHashCode() => HashCode.Combine(Down, Press);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool operator ==(InputFrame left, InputFrame right) => left.Equals(right);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool operator !=(InputFrame left, InputFrame right) => !left.Equals(right);
}
