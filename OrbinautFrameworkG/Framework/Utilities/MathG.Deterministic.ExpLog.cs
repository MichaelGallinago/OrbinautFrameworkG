using System.Diagnostics.CodeAnalysis;

#if DETERMINISTIC_MATH
namespace Framework.Utilities;

/// <remarks>
///     Deterministic exponential, logarithm, and power implementations in this partial file are pure managed
///     IEEE-754 routines using exponent splitting with standard Taylor/rational series.
/// </remarks>
public static partial class MathG
{
    private const double Sqrt2 = 1.41421356237309504880;
    private const double Ln2Hi = 6.93147180369123816490e-01;
    private const double Ln2Lo = 1.90821492927058770002e-10;
    private const double InvLn2 = 1.44269504088896340736;
    private const double InvLn10 = 0.43429448190325182765;
    private const double ExpOverflow = 709.782712893384;
    private const double ExpUnderflow = -745.1332191019412;
    private const double FloatIntegerLimit = 16777216f;
    private const double DoubleTwoPow54 = 18014398509481984.0;
    private const long DoubleMantissaMask = 0x000F_FFFF_FFFF_FFFFL;
    private const long DoubleExponentOne = 0x3FF0_0000_0000_0000L;
    private const long DoubleSubnormalLimit = 0x0010_0000_0000_0000L;

    private static float ExpCore(float x)
    {
        switch (x)
        {
            case float.NaN: return float.NaN;
            case 0f: return 1f;
        }

        if (float.IsPositiveInfinity(x)) return float.PositiveInfinity;
        if (float.IsNegativeInfinity(x)) return 0f;

        return (float)ExpDouble(x);
    }

    [SuppressMessage("ReSharper", "CompareOfFloatsByEqualityOperator")]
    private static float LogCore(float x)
    {
        switch (x)
        {
            case float.NaN:
            case < 0f: return float.NaN;
            case 0f: return float.NegativeInfinity;
        }

        if (float.IsPositiveInfinity(x)) return float.PositiveInfinity;
        if (x == 1f) return 0f;

        return (float)LogDouble(x);
    }

    private static float Log2Core(float x)
    {
        switch (x)
        {
            case float.NaN:
            case < 0f: return float.NaN;
            case 0f: return float.NegativeInfinity;
        }

        if (float.IsPositiveInfinity(x)) return float.PositiveInfinity;

        int bits = BitConverter.SingleToInt32Bits(x);
        if ((bits & FloatMantissaMask) == 0) return ((bits >> 23) & 0xFF) - 127;

        return (float)(LogDouble(x) * InvLn2);
    }

    [SuppressMessage("ReSharper", "CompareOfFloatsByEqualityOperator")]
    private static float Log10Core(float x)
    {
        switch (x)
        {
            case float.NaN:
            case < 0f: return float.NaN;
            case 0f: return float.NegativeInfinity;
        }

        if (float.IsPositiveInfinity(x)) return float.PositiveInfinity;
        if (x == 1f) return 0f;

        return (float)(LogDouble(x) * InvLn10);
    }

    [SuppressMessage("ReSharper", "CompareOfFloatsByEqualityOperator")]
    private static float PowCore(float x, float y)
    {
        if (TryPowSpecial(x, y, out float special)) return special;
        switch (y)
        {
            case 1f: return x;
            case 2f: return x * x;
        }

        if (x < 0f)
        {
            if (!IsFiniteInteger(y)) return float.NaN;

            double negMag = ExpDouble(y * LogDouble(-(double)x));
            return IsOddFiniteInteger(y) ? -(float)negMag : (float)negMag;
        }

        if (y == 0.5f) return MathF.Sqrt(x);

        return (float)ExpDouble(y * LogDouble(x));
    }

    [SuppressMessage("ReSharper", "CompareOfFloatsByEqualityOperator")]
    private static bool TryPowSpecial(float x, float y, out float result)
    {
        if (y == 0f || x == 1f)
        {
            result = 1f;
            return true;
        }

        if (float.IsNaN(x) || float.IsNaN(y))
        {
            result = float.NaN;
            return true;
        }

        if (x == 0f)
        {
            result = ResolvePowZeroBase(x, y);
            return true;
        }

        if (float.IsInfinity(y))
        {
            result = ResolvePowInfiniteExponent(x, y);
            return true;
        }

        if (float.IsInfinity(x))
        {
            result = ResolvePowInfiniteBase(x, y);
            return true;
        }

        result = 0f;
        return false;
    }

    private static float ResolvePowZeroBase(float x, float y)
    {
        bool xNeg = BitConverter.SingleToInt32Bits(x) < 0;
        bool odd = IsOddFiniteInteger(y);
        if (y > 0f) return odd && xNeg ? -0f : 0f;

        return odd && xNeg ? float.NegativeInfinity : float.PositiveInfinity;
    }

    [SuppressMessage("ReSharper", "CompareOfFloatsByEqualityOperator")]
    private static float ResolvePowInfiniteExponent(float x, float y)
    {
        float ax = MathF.Abs(x);
        if (ax == 1f) return 1f;

        bool grows = ax > 1f == y > 0f;
        return grows ? float.PositiveInfinity : 0f;
    }

    private static float ResolvePowInfiniteBase(float x, float y)
    {
        if (x > 0f) return y > 0f ? float.PositiveInfinity : 0f;

        bool odd = IsOddFiniteInteger(y);
        if (y > 0f) return odd ? float.NegativeInfinity : float.PositiveInfinity;

        return odd ? -0f : 0f;
    }

    [SuppressMessage("ReSharper", "CompareOfFloatsByEqualityOperator")]
    private static bool IsFiniteInteger(float y) =>
        float.IsFinite(y) && y == MathF.Truncate(y);

    [SuppressMessage("ReSharper", "CompareOfFloatsByEqualityOperator")]
    private static bool IsOddFiniteInteger(float y)
    {
        if (!float.IsFinite(y)) return false;

        float ay = MathF.Abs(y);
        if (ay >= FloatIntegerLimit) return false;

        var integer = (uint)ay;
        return integer == ay && (integer & 1u) != 0u;
    }

    private static double LogDouble(double x)
    {
        long bits = BitConverter.DoubleToInt64Bits(x);
        var exp = 0;
        if (bits < DoubleSubnormalLimit)
        {
            x *= DoubleTwoPow54;
            bits = BitConverter.DoubleToInt64Bits(x);
            exp -= 54;
        }

        exp += (int)((bits >> 52) - 1023L);
        double mantissa = BitConverter.Int64BitsToDouble((bits & DoubleMantissaMask) | DoubleExponentOne);
        if (mantissa >= Sqrt2)
        {
            mantissa *= 0.5;
            exp++;
        }

        double f = mantissa - 1.0;
        double s = f / (2.0 + f);
        double z = s * s;
        double poly = z * (1.0 / 3.0 + z * (1.0 / 5.0 + z * (1.0 / 7.0 + z * (1.0 / 9.0 +
                                                                              z * (1.0 / 11.0 +
                                                                                  z * (1.0 / 13.0 +
                                                                                      z * (1.0 / 15.0 +
                                                                                          z * (1.0 / 17.0))))))));
        double logMantissa = 2.0 * s * (1.0 + poly);
        double expDouble = exp;
        return expDouble * Ln2Hi + (logMantissa + expDouble * Ln2Lo);
    }

    private static double ExpDouble(double x)
    {
        switch (x)
        {
            case > ExpOverflow: return double.PositiveInfinity;
            case < ExpUnderflow: return 0.0;
        }

        var k = (int)(x * InvLn2 + (x >= 0.0 ? 0.5 : -0.5));
        double kd = k;
        double r = x - kd * Ln2Hi - kd * Ln2Lo;

        double poly = 1.0 + r * (1.0 + r * (0.5 + r * (1.0 / 6.0 + r * (1.0 / 24.0 + r * (1.0 / 120.0 +
            r * (1.0 / 720.0 + r * (1.0 / 5040.0 + r * (1.0 / 40320.0 + r * (1.0 / 362880.0 +
                                                                             r * (1.0 / 3628800.0 +
                                                                                 r * (1.0 / 39916800.0 +
                                                                                     r * (1.0 / 479001600.0))))))))))));

        if (k >= -1022) return poly * Pow2Double(k);

        return poly * Pow2Double(k + 512) * Pow2Double(-512);
    }

    private static double Pow2Double(int exp) =>
        BitConverter.Int64BitsToDouble((long)(exp + 1023) << 52);
}
#endif
