using Framework.Utilities;
using Godot;

namespace Framework.Window;

/// <summary>
///     Computes and caches logical display safe-area insets for mobile viewports.
/// </summary>
public static class DisplaySafeArea
{
    private static SafeAreaInsets _insets;

    public static SafeAreaInsets? Override
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            Changed?.Invoke();
        }
    }

    public static SafeAreaInsets Current => Override ?? _insets;

    public static SafeAreaInsets Compute(Rect2I safeArea, Vector2I windowSize, Vector2I viewportSize)
    {
        if (safeArea.Size.X <= 0 || safeArea.Size.Y <= 0 ||
            windowSize.X <= 0 || windowSize.Y <= 0 ||
            viewportSize.X <= 0 || viewportSize.Y <= 0) return SafeAreaInsets.Zero;

        int physLeft = Math.Max(0, safeArea.Position.X);
        int physTop = Math.Max(0, safeArea.Position.Y);
        int physRight = Math.Max(0, windowSize.X - (safeArea.Position.X + safeArea.Size.X));
        int physBottom = Math.Max(0, windowSize.Y - (safeArea.Position.Y + safeArea.Size.Y));

        int left = Mathf.CeilToInt(physLeft * (float)viewportSize.X / windowSize.X);
        int top = Mathf.CeilToInt(physTop * (float)viewportSize.Y / windowSize.Y);
        int right = Mathf.CeilToInt(physRight * (float)viewportSize.X / windowSize.X);
        int bottom = Mathf.CeilToInt(physBottom * (float)viewportSize.Y / windowSize.Y);

        if (left + right >= viewportSize.X || top + bottom >= viewportSize.Y) return SafeAreaInsets.Zero;

        return new SafeAreaInsets(left, top, right, bottom);
    }

    public static void Refresh(Godot.Window? root, Vector2I resolution)
    {
        SafeAreaInsets next;
        if (!PlatformInfo.IsMobilePlatform || DisplayServerUtils.IsHeadless)
        {
            next = SafeAreaInsets.Zero;
        }
        else
        {
            Rect2I safeArea = DisplayServer.GetDisplaySafeArea();
            Vector2I windowSize = root is { Size: { X: > 0, Y: > 0 } }
                ? root.Size
                : DisplayServer.WindowGetSize();
            if (windowSize.X <= 0 || windowSize.Y <= 0)
                windowSize = DisplayServer.ScreenGetSize();

            next = Compute(safeArea, windowSize, resolution);
        }

        if (next == _insets) return;

        _insets = next;
        Changed?.Invoke();
    }

    public static event Action? Changed;
}
