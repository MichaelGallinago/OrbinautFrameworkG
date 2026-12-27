#if DETERMINISTIC_MATH
namespace Framework.Utilities;

/// <remarks>
///     Deterministic trigonometric implementations in this partial file are pure managed IEEE-754 routines:
///     trigonometric kernels, Cody-Waite <c>pi/2</c> constants, and <c>atan</c> minimax coefficients are derived from
///     Netlib <c>fdlibm</c>; large-angle reduction uses Payne-Hanek range reduction with a 288-bit <c>2/pi</c> table.
/// </remarks>
public static partial class MathG
{
    private const double HalfPi = 1.57079632679489661923;
    private const double QuarterPi = 0.78539816339744830962;
    private const double InvHalfPi = 0.63661977236758138243;
    private const double HalfPiPart1 = 1.57079632673412561417e+00;
    private const double HalfPiPart2 = 6.07710050650619224932e-11;
    private const double HalfPiPart3 = 2.02226624879595063154e-21;
    private const double CodyWaiteThreshold = 524288.0;

    private const double S1 = -1.66666666666666324348e-01;
    private const double S2 = 8.33333333332248946124e-03;
    private const double S3 = -1.98412698298579493134e-04;
    private const double S4 = 2.75573137070700676789e-06;
    private const double S5 = -2.50507602534068634195e-08;
    private const double S6 = 1.58969099521155010221e-10;

    private const double C1 = 4.16666666666666019037e-02;
    private const double C2 = -1.38888888888741095749e-03;
    private const double C3 = 2.48015872894767294178e-05;
    private const double C4 = -2.75573143513906633035e-07;
    private const double C5 = 2.08757232129817482790e-09;
    private const double C6 = -1.13596475577881948265e-11;

    private const double TanPiOver8 = 0.41421356237309504880;
    private const double Tan3PiOver8 = 2.41421356237309504880;
    private const double Atan0 = 3.33333333333329318027e-01;
    private const double Atan1 = -1.99999999998764832476e-01;
    private const double Atan2Coefficient = 1.42857142725034663711e-01;
    private const double Atan3 = -1.11111104054623557880e-01;
    private const double Atan4 = 9.09088713343650656196e-02;
    private const double Atan5 = -7.69187620504482999495e-02;
    private const double Atan6 = 6.66107313738753120669e-02;
    private const double Atan7 = -5.83357013379057348645e-02;
    private const double Atan8 = 4.97687799461593236017e-02;
    private const double Atan9 = -3.65315727442169155270e-02;
    private const double Atan10 = 1.62858201153657823623e-02;

    private const int FloatHiddenBit = 0x0080_0000;
    private const int FloatMantissaMask = 0x007F_FFFF;

    private static ReadOnlySpan<uint> TwoOverPiWords =>
    [
        0xA2F9836Eu, 0x4E441529u, 0xFC2757D1u, 0xF534DDC0u,
        0xDB629599u, 0x3C439041u, 0xFE5163ABu, 0xDEBBC561u,
        0xB7246E3Au
    ];

    private static float SinCore(float x)
    {
        if (!float.IsFinite(x)) return float.NaN;
        if (x == 0f) return x;

        float ax = MathF.Abs(x);
        int quadrant = ReduceAngle(ax, out double r);
        double sinVal = EvaluateSinForQuadrant(quadrant, r);
        return x < 0f ? -(float)sinVal : (float)sinVal;
    }

    private static float CosCore(float x)
    {
        if (!float.IsFinite(x)) return float.NaN;
        if (x == 0f) return 1f;

        float ax = MathF.Abs(x);
        int quadrant = ReduceAngle(ax, out double r);
        return (float)EvaluateCosForQuadrant(quadrant, r);
    }

    private static (float Sin, float Cos) SinCosCore(float x)
    {
        if (!float.IsFinite(x)) return (float.NaN, float.NaN);
        if (x == 0f) return (x, 1f);

        float ax = MathF.Abs(x);
        int quadrant = ReduceAngle(ax, out double r);
        double sinAbs = EvaluateSinForQuadrant(quadrant, r);
        double cosAbs = EvaluateCosForQuadrant(quadrant, r);
        return (x < 0f ? -(float)sinAbs : (float)sinAbs, (float)cosAbs);
    }

    private static float TanCore(float x)
    {
        if (!float.IsFinite(x)) return float.NaN;
        if (x == 0f) return x;

        float ax = MathF.Abs(x);
        int quadrant = ReduceAngle(ax, out double r);
        double sinAbs = EvaluateSinForQuadrant(quadrant, r);
        double cosAbs = EvaluateCosForQuadrant(quadrant, r);
        double tanVal = (x < 0f ? -sinAbs : sinAbs) / cosAbs;
        return (float)tanVal;
    }

    private static float AtanCore(float x)
    {
        switch (x)
        {
            case float.NaN: return float.NaN;
            case 0f: return x;
        }

        if (float.IsPositiveInfinity(x)) return (float)HalfPi;
        if (float.IsNegativeInfinity(x)) return -(float)HalfPi;

        return (float)AtanDouble(x);
    }

    private static float Atan2Core(float y, float x)
    {
        if (TryAtan2Special(y, x, out float special)) return special;

        double yd = y;
        double xd = x;
        double angle = AtanDouble(Math.Abs(yd / xd));

        if (xd < 0.0)
            angle = Math.PI - angle;

        return yd < 0.0 ? -(float)angle : (float)angle;
    }

    private static float AsinCore(float x)
    {
        switch (x)
        {
            case float.NaN: return float.NaN;
            case 0f: return x;
        }

        double ax = Math.Abs((double)x);
        switch (ax)
        {
            case > 1.0: return float.NaN;
            case 1.0: return x > 0f ? (float)HalfPi : -(float)HalfPi;
        }

        double denom = Math.Sqrt((1.0 - ax) * (1.0 + ax));
        double angle = AtanDouble(ax / denom);
        return x < 0f ? -(float)angle : (float)angle;
    }

    private static float AcosCore(float x)
    {
        switch (x)
        {
            case float.NaN: return float.NaN;
            case 1f: return 0f;
            case -1f: return (float)Math.PI;
        }

        double xd = x;
        if (Math.Abs(xd) > 1.0) return float.NaN;

        double ratio = Math.Sqrt((1.0 - xd) / (1.0 + xd));
        return (float)(2.0 * AtanDouble(ratio));
    }

    private static bool TryAtan2Special(float y, float x, out float result)
    {
        if (float.IsNaN(y) || float.IsNaN(x))
        {
            result = float.NaN;
            return true;
        }

        if (y == 0f)
        {
            bool yNeg = BitConverter.SingleToInt32Bits(y) < 0;
            bool xNeg = BitConverter.SingleToInt32Bits(x) < 0;
            result = x > 0f || (x == 0f && !xNeg)
                ? yNeg ? -0f : 0f
                : yNeg
                    ? -(float)Math.PI
                    : (float)Math.PI;
            return true;
        }

        if (x == 0f)
        {
            result = y > 0f ? (float)HalfPi : -(float)HalfPi;
            return true;
        }

        if (float.IsInfinity(x) || float.IsInfinity(y))
        {
            result = ResolveAtan2Infinity(y, x);
            return true;
        }

        result = 0f;
        return false;
    }

    private static float ResolveAtan2Infinity(float y, float x)
    {
        if (float.IsInfinity(y) && float.IsInfinity(x))
        {
            double baseAngle = x > 0f ? QuarterPi : 3.0 * QuarterPi;
            return y > 0f ? (float)baseAngle : -(float)baseAngle;
        }

        if (float.IsInfinity(y)) return y > 0f ? (float)HalfPi : -(float)HalfPi;

        if (x > 0f) return y > 0f ? 0f : -0f;

        return y > 0f ? (float)Math.PI : -(float)Math.PI;
    }

    private static int ReduceAngle(float ax, out double reduced)
    {
        double xd = ax;
        if (!(xd < CodyWaiteThreshold)) return ReduceLargeAngle(ax, out reduced);

        var k = (long)(xd * InvHalfPi + 0.5);
        double kd = k;
        reduced = xd - kd * HalfPiPart1 - kd * HalfPiPart2 - kd * HalfPiPart3;
        return (int)(k & 3L);
    }

    private static int ReduceLargeAngle(float ax, out double reduced)
    {
        int bits = BitConverter.SingleToInt32Bits(ax);
        int exp = (bits >> 23) & 0xFF;
        var mantissa = (uint)((bits & FloatMantissaMask) | FloatHiddenBit);
        int shiftBase = exp - 127 - 23;

        UInt128 acc = UInt128.Zero;
        ReadOnlySpan<uint> words = TwoOverPiWords;
        for (var i = 0; i < words.Length; i++)
        {
            int shift = shiftBase - 32 * (i + 1) + 126;
            if (shift >= 128) continue;
            if (shift <= -56) break;

            UInt128 product = (UInt128)mantissa * words[i];
            acc += shift >= 0 ? product << shift : product >> -shift;
        }

        var quadrant = (int)(acc >> 126);
        UInt128 fracMask = ((UInt128)1 << 126) - 1;
        UInt128 frac = acc & fracMask;
        UInt128 halfUnit = (UInt128)1 << 125;

        var sign = 1.0;
        if (frac >= halfUnit)
        {
            quadrant = (quadrant + 1) & 3;
            frac = ((UInt128)1 << 126) - frac;
            sign = -1.0;
        }

        if (frac == UInt128.Zero)
        {
            reduced = 0.0;
            return quadrant;
        }

        var leadingZeros = (int)UInt128.LeadingZeroCount(frac);
        int msbIndex = 127 - leadingZeros;
        double fractionValue;
        if (msbIndex >= 52)
        {
            var sig = (ulong)(frac >> (msbIndex - 52));
            fractionValue = sig * Pow2Double(msbIndex - 52 - 126);
        }
        else
        {
            fractionValue = (ulong)frac * Pow2Double(-126);
        }

        reduced = sign * fractionValue * HalfPi;
        return quadrant;
    }

    private static double EvaluateSinForQuadrant(int quadrant, double r) => quadrant switch
    {
        0 => KernelSin(r),
        1 => KernelCos(r),
        2 => -KernelSin(r),
        _ => -KernelCos(r)
    };

    private static double EvaluateCosForQuadrant(int quadrant, double r) => quadrant switch
    {
        0 => KernelCos(r),
        1 => -KernelSin(r),
        2 => -KernelCos(r),
        _ => KernelSin(r)
    };

    private static double KernelSin(double x)
    {
        double z = x * x;
        double v = z * x;
        double r = S2 + z * (S3 + z * (S4 + z * (S5 + z * S6)));
        return x + v * (S1 + z * r);
    }

    private static double KernelCos(double x)
    {
        double z = x * x;
        double r = z * (C1 + z * (C2 + z * (C3 + z * (C4 + z * (C5 + z * C6)))));
        double hz = 0.5 * z;
        double w = 1.0 - hz;
        return w + (1.0 - w - hz + z * r);
    }

    private static double AtanDouble(double x)
    {
        double ax = Math.Abs(x);
        double u;
        double offset;

        switch (ax)
        {
            case <= TanPiOver8:
                u = ax;
                offset = 0.0;
                break;
            case <= Tan3PiOver8:
                u = (ax - 1.0) / (ax + 1.0);
                offset = QuarterPi;
                break;
            default:
                u = -1.0 / ax;
                offset = HalfPi;
                break;
        }

        double z = u * u;
        double w = z * z;
        double s1 = z * (Atan0 + w * (Atan2Coefficient + w * (Atan4 + w * (Atan6 + w * (Atan8 + w * Atan10)))));
        double s2 = w * (Atan1 + w * (Atan3 + w * (Atan5 + w * (Atan7 + w * Atan9))));
        double result = offset + u - u * (s1 + s2);
        return x < 0.0 ? -result : result;
    }
}
#endif
