using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace Framework.Utilities;

/// <summary>
///     Provides framework math helpers and deterministic single-precision transcendental functions.
/// </summary>
public static partial class MathG
{
    private const float HalfCircleDegrees = 180f;
    private const float DecibelScaleFactor = 20f;

    public const float SixteenthCircle = MathF.PI * 0.125f;
    public const float EighthCircle = MathF.PI * 0.25f;
    public const float QuarterCircle = MathF.PI * 0.5f;
    public const float ThreeEighthCircle = MathF.PI * 0.75f;
    public const float HalfCircle = MathF.PI;
    public const float FiveEighthCircle = MathF.PI * 1.25f;
    public const float ThreeQuarterCircle = MathF.PI * 1.5f;
    public const float SevenEighthCircle = MathF.PI * 1.75f;
    public const float FifteenSixteenthCircle = MathF.PI * 1.875f;

    public const int AngleRawMax = 256;
    public const float AngleIncrement = MathF.Tau / AngleRawMax;
    public const float DegreesToRadians = HalfCircle / HalfCircleDegrees;
    public const float RadiansToDegrees = HalfCircleDegrees / HalfCircle;

    private const float AngleIncrementFactor = AngleRawMax / MathF.Tau;
    private const float MinLinearVolume = 0.0001f;
    private const float MinPerceptualDecibels = -40f;
    private const float SilentDecibels = -80f;

    /// <summary>
    ///     Whether managed cross-platform deterministic transcendental math is active.
    /// </summary>
    public static bool IsDeterministic =>
#if DETERMINISTIC_MATH
        true;
#else
        false;
#endif

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Sin(float x) =>
#if DETERMINISTIC_MATH
        SinCore(x);
#else
        MathF.Sin(x);
#endif

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Cos(float x) =>
#if DETERMINISTIC_MATH
        CosCore(x);
#else
        MathF.Cos(x);
#endif

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static (float Sin, float Cos) SinCos(float x) =>
#if DETERMINISTIC_MATH
        SinCosCore(x);
#else
        MathF.SinCos(x);
#endif

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Tan(float x) =>
#if DETERMINISTIC_MATH
        TanCore(x);
#else
        MathF.Tan(x);
#endif

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Atan(float x) =>
#if DETERMINISTIC_MATH
        AtanCore(x);
#else
        MathF.Atan(x);
#endif

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Atan2(float y, float x) =>
#if DETERMINISTIC_MATH
        Atan2Core(y, x);
#else
        MathF.Atan2(y, x);
#endif

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Asin(float x) =>
#if DETERMINISTIC_MATH
        AsinCore(x);
#else
        MathF.Asin(x);
#endif

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Acos(float x) =>
#if DETERMINISTIC_MATH
        AcosCore(x);
#else
        MathF.Acos(x);
#endif

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Exp(float x) =>
#if DETERMINISTIC_MATH
        ExpCore(x);
#else
        MathF.Exp(x);
#endif

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Log(float x) =>
#if DETERMINISTIC_MATH
        LogCore(x);
#else
        MathF.Log(x);
#endif

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Log2(float x) =>
#if DETERMINISTIC_MATH
        Log2Core(x);
#else
        MathF.Log2(x);
#endif

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Log10(float x) =>
#if DETERMINISTIC_MATH
        Log10Core(x);
#else
        MathF.Log10(x);
#endif

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Pow(float x, float y) =>
#if DETERMINISTIC_MATH
        PowCore(x, y);
#else
        MathF.Pow(x, y);
#endif

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Sqrt(float x) => MathF.Sqrt(x);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Clamp01(float value) => Math.Clamp(value, 0f, 1f);

    /// <summary>
    ///     Calculates the movement of a value over one physics step from its previous and current per-tick values.
    ///     The previous and current values are the endpoints of a linear ramp, so their sum over the base steps of the
    ///     step is exact for a constant acceleration. At a step scale of one the result is the current value.
    /// </summary>
    /// <param name="previous">The value at the start of the physics step.</param>
    /// <param name="current">The value at the end of the physics step.</param>
    /// <param name="stepScale">The number of 60 Hz base steps covered by the physics step.</param>
    /// <returns>The distance covered by the value during the physics step.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float StepDelta(float previous, float current, float stepScale)
    {
        if (stepScale.IsExactlyEqual(1f)) return current;
        float scale = Clamp01(stepScale);
        return ((scale - 1f) * previous + (scale + 1f) * current) * 0.5f;
    }

    /// <summary>
    ///     Calculates the movement of a value over one physics step for a value whose acceleration is applied after the
    ///     movement, so the movement lags the ramp by one base step. At a step scale of one the result is the previous
    ///     value, which preserves the original move-then-accelerate order.
    /// </summary>
    /// <param name="previous">The value at the start of the physics step.</param>
    /// <param name="current">The value at the end of the physics step.</param>
    /// <param name="stepScale">The number of 60 Hz base steps covered by the physics step.</param>
    /// <returns>The distance covered by the value during the physics step.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float StepDeltaLagging(float previous, float current, float stepScale) =>
        stepScale.IsExactlyEqual(1f) ? previous : StepDelta(current, previous, stepScale);

    /// <summary>
    ///     Calculates the current value that makes <see cref="StepDelta" /> cover the requested distance from the
    ///     previous value over one physics step. Used to clamp a movement to a collision surface while keeping the
    ///     result independent of the tick rate. At a step scale of one the result is the distance itself.
    /// </summary>
    /// <param name="previous">The value at the start of the physics step.</param>
    /// <param name="distance">The distance the physics step must cover.</param>
    /// <param name="stepScale">The number of 60 Hz base steps covered by the physics step.</param>
    /// <returns>The value that produces the requested distance.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float StepDeltaInverse(float previous, float distance, float stepScale)
    {
        if (stepScale.IsExactlyEqual(1f)) return distance;
        float scale = Clamp01(stepScale);
        return (2f * distance - (scale - 1f) * previous) / (scale + 1f);
    }

    /// <summary>
    ///     Moves a value toward a target by at most the given step. If the target is closer than the step, the target
    ///     itself is returned, so the value never overshoots.
    /// </summary>
    /// <param name="from">The current value.</param>
    /// <param name="to">The target value.</param>
    /// <param name="delta">The maximum distance to move, expected to be non-negative.</param>
    /// <returns>The new value, moved toward <paramref name="to" /> by up to <paramref name="delta" />.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float MoveToward(float from, float to, float delta) =>
        Math.Abs(to - from) <= delta ? to : from + Math.Sign(to - from) * delta;

    /// <summary>
    ///     Moves a value toward a target by at most the given step, like <see cref="MoveToward" />, and reports
    ///     whether the target was reached.
    /// </summary>
    /// <param name="from">The current value.</param>
    /// <param name="to">The target value.</param>
    /// <param name="delta">The maximum distance to move, expected to be non-negative.</param>
    /// <param name="isFinished">
    ///     <see langword="true" /> if the target was within <paramref name="delta" /> and has been reached;
    ///     otherwise, <see langword="false" />.
    /// </param>
    /// <returns>The new value, moved toward <paramref name="to" /> by up to <paramref name="delta" />.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float MoveTowardChecked(float from, float to, float delta, out bool isFinished)
    {
        isFinished = Math.Abs(to - from) <= delta;
        return isFinished ? to : from + Math.Sign(to - from) * delta;
    }

    /// <summary>
    ///     Determines whether two floating-point values are approximately equal. Exactly equal values always match,
    ///     which also covers equal infinities, where the difference would not be finite.
    /// </summary>
    /// <param name="a">The first value.</param>
    /// <param name="b">The second value.</param>
    /// <param name="tolerance">The exclusive upper bound for the absolute difference between the values.</param>
    /// <returns>
    ///     <see langword="true" /> if the values are exactly equal or differ by less than
    ///     <paramref name="tolerance" />; otherwise, <see langword="false" />.
    /// </returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsEqualApprox(float a, float b, float tolerance) =>
        a.IsExactlyEqual(b) || Math.Abs(a - b) < tolerance;

    /// <summary>
    ///     Converts an angle in radians to a raw angle (256-step system).
    /// </summary>
    /// <param name="angle">The angle in radians to convert.</param>
    /// <returns>The raw angle value (0 to 255).</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int GetAngleRaw(float angle) =>
        (int)Math.Round((MathF.Tau - angle) * AngleIncrementFactor, MidpointRounding.AwayFromZero);

    /// <summary>
    ///     Converts a raw angle to radians.
    /// </summary>
    /// <param name="raw">The raw angle to convert.</param>
    /// <returns>The angle in radians.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float GetAngle(int raw) => (AngleRawMax - raw) * AngleIncrement % MathF.Tau;

    /// <summary>
    ///     Rounds an angle to the nearest angle from the 256-step raw system, expressed in radians.
    /// </summary>
    /// <param name="angle">The angle in radians to round.</param>
    /// <returns>The rounded angle in radians.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float GetAngleRounded(float angle) =>
        MathF.Round(angle * AngleIncrementFactor, MidpointRounding.AwayFromZero) * AngleIncrement;

    /// <summary>
    ///     Calculates the angle of a vector in radians.
    /// </summary>
    /// <param name="x">The x-component of the vector.</param>
    /// <param name="y">The y-component of the vector.</param>
    /// <returns>The angle in radians.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float GetVector(float x, float y) =>
        ((Atan2(-y, x) + QuarterCircle) % MathF.Tau + MathF.Tau) % MathF.Tau;

    /// <summary>
    ///     Calculates the angle of a vector and rounds it to the nearest angle from the 256-step raw system,
    ///     expressed in radians.
    /// </summary>
    /// <param name="x">The x-component of the vector.</param>
    /// <param name="y">The y-component of the vector.</param>
    /// <returns>The rounded angle in radians.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float GetVectorRounded(float x, float y) => GetAngleRounded(GetVector(x, y));

    /// <summary>
    ///     Calculates the direction from the first point to the second point in radians. The Y axis is expected to
    ///     point down (screen coordinates), so the angle is 0 to the right and increases counterclockwise on screen:
    ///     up is pi/2, left is pi, down is 3*pi/2.
    /// </summary>
    /// <param name="x1">The x-coordinate of the origin point.</param>
    /// <param name="y1">The y-coordinate of the origin point.</param>
    /// <param name="x2">The x-coordinate of the target point.</param>
    /// <param name="y2">The y-coordinate of the target point.</param>
    /// <returns>The direction in radians, in the range [0, 2*pi).</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float PointDirection(float x1, float y1, float x2, float y2)
    {
        float angle = Atan2(y1 - y2, x2 - x1);
        if (angle < 0f)
            angle += MathF.Tau;

        return angle >= MathF.Tau ? 0f : angle;
    }

    /// <summary>
    ///     Oscillates a value using the sine function.
    /// </summary>
    /// <param name="start">The base value to oscillate from.</param>
    /// <param name="angle">The current angle or time value in radians.</param>
    /// <param name="distance">The amplitude of the oscillation.</param>
    /// <returns>The rounded oscillated value.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float OscillateX(float start, float angle, float distance)
    {
        float value = start + Sin(angle) * distance;
        return MathF.Round(value, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    ///     Oscillates a value using the cosine function.
    /// </summary>
    /// <param name="start">The base value to oscillate from.</param>
    /// <param name="angle">The current angle or time value in radians.</param>
    /// <param name="distance">The amplitude (radius) of the oscillation.</param>
    /// <returns>The rounded oscillated value.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float OscillateY(float start, float angle, float distance)
    {
        float value = start + Cos(angle) * distance;
        return MathF.Round(value, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    ///     Converts a linear volume to decibels. The input is clamped to the range [0.0001, 1] first, so silence maps
    ///     to -80 dB instead of negative infinity and values above full scale never exceed 0 dB.
    /// </summary>
    /// <param name="linearVolume">The linear volume, where 1 is full scale.</param>
    /// <returns>The volume in decibels, in the range [-80, 0].</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float ToDecibels(float linearVolume) =>
        Log10(Math.Clamp(linearVolume, MinLinearVolume, 1f)) * DecibelScaleFactor;

    /// <summary>
    ///     Converts a normalised perceptual volume setting in [0, 1] to decibels on a uniform [-40, 0] dB scale,
    ///     mapping zero or negative values to -80 dB silence.
    /// </summary>
    /// <param name="volume">The normalised volume setting, where 0 is silent and 1 is full scale.</param>
    /// <returns>The volume in decibels.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float PerceptualVolumeToDecibels(float volume) =>
        volume <= 0f ? SilentDecibels : Clamp01(volume) * -MinPerceptualDecibels + MinPerceptualDecibels;

    /// <summary>
    ///     Unlike <see cref="Math.Clamp(float,float,float)" />, the upper bound wins when
    ///     <paramref name="max" /> &lt; <paramref name="min" /> (e.g. a room smaller than the camera).
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float ClampMaxWins(float value, float min, float max) => MathF.Min(MathF.Max(value, min), max);

    /// <param name="x">The value to compare.</param>
    extension(float x)
    {
        /// <summary>
        ///     Determines whether two floating-point values are exactly equal, without any tolerance. Wraps the
        ///     <c>==</c> operator so that intentional exact comparisons are explicit and the analyser warning is
        ///     suppressed in one place.
        /// </summary>
        /// <param name="value">The value to compare with.</param>
        /// <returns>
        ///     <see langword="true" /> if the values are exactly equal;
        ///     otherwise, <see langword="false" />.
        /// </returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        [SuppressMessage("ReSharper", "CompareOfFloatsByEqualityOperator")]
        public bool IsExactlyEqual(float value) => x == value;
    }
}
