using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;
using Framework.Utilities;
using Godot;

namespace Framework.Core;

public struct AspectRatio : IEquatable<AspectRatio>
{
    public const int ScaleMin = 1;
    public const int ClassicMinWidth = 320;

    private const int ReferenceDivisor = 8;
    private const int MinAutoHeight = 224;
    private const int FallbackMaxScale = 4;
    private const string AutoLabel = "AUTO";
    private const string FullResolutionLabel = "FULL";

    public static readonly AspectRatio Auto = default;
    public static readonly Vector2I ReferenceResolution = new(424, 240);

    public static readonly AspectRatio Reference =
        new(ReferenceResolution.X, ReferenceResolution.Y, ReferenceDivisor);

    public static readonly AspectRatio[] BuiltIn =
    [
        Auto, new(16, 9), Reference, new(8, 5), new(4, 3), new(7, 3), new(32, 9)
    ];

    public static readonly Dictionary<AspectRatio, string> AspectNameOverrides = new()
    {
        [Reference] = "MANIA",
        [new AspectRatio(8, 5)] = "16:10",
        [new AspectRatio(7, 3)] = "21:9",
        [new AspectRatio(64, 27)] = "21:9",
        [new AspectRatio(43, 18)] = "21:9",
        [new AspectRatio(12, 5)] = "21:9",
        [new AspectRatio(39, 18)] = "19.5:9",
        [new AspectRatio(2, 1)] = "18:9"
    };

    [JsonInclude] public int X;
    [JsonInclude] public int Y;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public AspectRatio(int x, int y)
    {
        X = x;
        Y = y;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public AspectRatio(int width, int height, int greatestCommonDivisor)
    {
        X = width / greatestCommonDivisor;
        Y = height / greatestCommonDivisor;
    }

    /// <summary>
    ///     Indicates whether this aspect ratio adapts automatically to the active display for optimal integer scaling.
    /// </summary>
    [JsonIgnore]
    public bool IsAuto
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => X <= 0 || Y <= 0;
    }

    [JsonIgnore]
    public float Ratio
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get
        {
            if (!IsAuto) return (float)X / Y;
            Vector2I resolution = MinResolution;
            return (float)resolution.X / resolution.Y;
        }
    }

    [JsonIgnore]
    public Vector2I MinResolution
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => GetMinResolution();
    }

    /// <summary>
    ///     Computes the optimal base resolution for <see cref="Auto" /> mode at the maximum integer scale fitting
    ///     <paramref name="screenSize" />.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector2I ComputeAutoResolution(Vector2I screenSize)
    {
        if (screenSize.X <= 0 || screenSize.Y <= 0) return ReferenceResolution;

        int scale = Math.Max(ScaleMin, Math.Min(screenSize.X / ClassicMinWidth, screenSize.Y / ReferenceResolution.Y));
        return new Vector2I(
            Math.Max(ClassicMinWidth, screenSize.X / scale),
            Math.Max(MinAutoHeight, screenSize.Y / scale));
    }

    /// <summary>
    ///     Gets the optimal <see cref="Auto" /> base resolution for the specified screen.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector2I GetAutoResolution(int screen = -1)
    {
        if (DisplayServerUtils.IsHeadless) return ReferenceResolution;

        if (screen < 0)
            screen = DisplayServer.WindowGetCurrentScreen();

        return ComputeAutoResolution(DisplayServer.ScreenGetSize(screen));
    }

    /// <summary>
    ///     Returns the logical base resolution for this aspect ratio on a display of <paramref name="screenSize" />.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Vector2I GetMinResolution(Vector2I screenSize) =>
        IsAuto ? ComputeAutoResolution(screenSize) : ComputePresetResolution();

    /// <summary>
    ///     Returns the logical base resolution for this aspect ratio on the specified screen.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Vector2I GetMinResolution(int screen = -1) =>
        IsAuto ? GetAutoResolution(screen) : ComputePresetResolution();

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Vector2I ComputePresetResolution()
    {
        var width = (int)((long)ReferenceResolution.Y * X / Y);
        if (width >= ClassicMinWidth)
            return new Vector2I(width, ReferenceResolution.Y);

        return new Vector2I(ClassicMinWidth, (int)((long)ClassicMinWidth * Y / X));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int GetMaxScale(int maxWidth, int maxHeight)
    {
        if (maxWidth <= 0 || maxHeight <= 0) return ScaleMin;

        Vector2I minResolution = GetMinResolution(new Vector2I(maxWidth, maxHeight));
        return Math.Max(ScaleMin, Math.Min(maxWidth / minResolution.X, maxHeight / minResolution.Y));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int GetMaxScale(int screen = -1)
    {
        if (DisplayServerUtils.IsHeadless) return FallbackMaxScale;

        if (screen < 0)
            screen = DisplayServer.WindowGetCurrentScreen();

        Vector2I screenSize = DisplayServer.ScreenGetSize(screen);
        if (screenSize.X <= 0 || screenSize.Y <= 0) return FallbackMaxScale;

        return GetMaxScale(screenSize.X, screenSize.Y);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int ClampScale(int scale, int screen = -1) => Math.Clamp(scale, ScaleMin, GetMaxScale(screen));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public string[] GetResolutionNames(Vector2I displaySize)
    {
        int count = GetMaxScale(displaySize.X, displaySize.Y);
        Vector2I minResolution = GetMinResolution(displaySize);
        var aspectRatios = new string[count + 1];
        aspectRatios[0] = FullResolutionLabel;
        for (int i = ScaleMin; i <= count; i++)
        {
            Vector2I resolution = minResolution * i;
            aspectRatios[i] = $"{resolution.X}:{resolution.Y}";
        }

        return aspectRatios;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Vector2I GetScaledResolution(int scale) => MinResolution * scale;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public override string ToString() => IsAuto ? AutoLabel : $"{X}:{Y}";

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public override int GetHashCode() => HashCode.Combine(X, Y);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public override bool Equals(object? obj) => obj is AspectRatio ratio && Equals(ratio);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool Equals(AspectRatio ratio) => ratio.X == X && ratio.Y == Y;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static string[] GetRatioNames(AspectRatio[] ratios)
    {
        var aspectRatios = new string[ratios.Length];
        for (var i = 0; i < ratios.Length; i++)
            aspectRatios[i] = ratios[i].FormattedName;

        return aspectRatios;
    }

    [JsonIgnore]
    public string FormattedName =>
        IsAuto ? AutoLabel : AspectNameOverrides.TryGetValue(this, out string? name) ? name : ToString();

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int ComputeGcd(int a, int b)
    {
        while (b != 0)
            (a, b) = (b, a % b);

        return Math.Abs(a);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static AspectRatio FromSize(int width, int height)
    {
        if (width <= 0 || height <= 0) return Reference;
        int gcd = ComputeGcd(width, height);
        return new AspectRatio(width, height, gcd > 0 ? gcd : 1);
    }

    public static AspectRatio GetScreenAspectRatio(int screen = -1)
    {
        if (DisplayServerUtils.IsHeadless) return Reference;

        if (screen < 0)
            screen = DisplayServer.WindowGetCurrentScreen();

        Vector2I size = DisplayServer.ScreenGetSize(screen);
        return size.X <= 0 || size.Y <= 0 ? Reference : FromSize(size.X, size.Y);
    }

    /// <summary>
    ///     Returns the built-in aspect ratios, appending <paramref name="currentSetting" /> if it is a custom ratio.
    /// </summary>
    public static AspectRatio[] GetAvailableRatios(AspectRatio currentSetting = default)
    {
        if (currentSetting.IsAuto || Array.IndexOf(BuiltIn, currentSetting) >= 0) return BuiltIn;

        var result = new AspectRatio[BuiltIn.Length + 1];
        Array.Copy(BuiltIn, 0, result, 0, BuiltIn.Length);
        result[BuiltIn.Length] = currentSetting;
        return result;
    }

    public static bool TryParse(string? text, out AspectRatio ratio)
    {
        ratio = default;
        if (string.IsNullOrWhiteSpace(text)) return false;

        ReadOnlySpan<char> span = text.AsSpan().Trim();
        if (span.Equals(AutoLabel, StringComparison.OrdinalIgnoreCase))
        {
            ratio = Auto;
            return true;
        }

        int colon = span.IndexOf(':');
        if (colon <= 0 || colon >= span.Length - 1) return false;

        if (!int.TryParse(span[..colon], CultureInfo.InvariantCulture, out int x) ||
            !int.TryParse(span[(colon + 1)..], CultureInfo.InvariantCulture, out int y) ||
            x <= 0 || y <= 0)
            return false;

        ratio = new AspectRatio(x, y);
        return true;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool operator ==(AspectRatio left, AspectRatio right) => left.Equals(right);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool operator !=(AspectRatio left, AspectRatio right) => !(left == right);
}
