using Framework.Core;
using Framework.Save;
using Framework.Utilities;
using Godot;

namespace Framework.Window;

public static class WindowManager
{
    private const int DefaultRefreshRate = 60;
    private const int FallbackScreenScale = 2;

    public static readonly Vector2I DesktopMinWindowSize = new(320, 224);

    private static Godot.Window? _root;
    private static AspectRatio _ratio;
    private static bool _ratioInitialized;
    private static Vector2I _cachedResolution;
    private static bool _resolutionCacheValid;
    private static bool _suppressSizeChanged;

    /// <summary>
    ///     Active safe area insets in logical viewport pixels.
    /// </summary>
    public static SafeAreaInsets SafeAreaInsets => DisplaySafeArea.Current;

    /// <summary>
    ///     Window scale factor.
    /// </summary>
    public static int WindowScale
    {
        get => Settings.WindowScale;
        set => Settings.WindowScale = value;
    }

    public static ScaleMode ScaleMode
    {
        get => Settings.ScaleMode;
        set => SetScaleMode(value);
    }

    public static bool VSync => Settings.VSync;
    public static string WindowName { get; private set; } = string.Empty;

    public static AspectRatio Ratio
    {
        get
        {
            if (_ratioInitialized) return _ratio;

            _ratio = Settings.AspectRatio;
            _ratioInitialized = true;
            UpdateCachedResolution();

            return _ratio;
        }
    }

    public static WindowMode Mode { get; private set; } = WindowMode.Windowed;

    public static bool Fullscreen => Mode != WindowMode.Windowed;

    public static bool CursorHidden { get; private set; }
    public static Vector2I WindowSize { get; private set; }

    /// <summary>
    ///     Current logical resolution of the game viewport.
    /// </summary>
    public static Vector2I Resolution
    {
        get
        {
            if (!_resolutionCacheValid)
                UpdateCachedResolution();
            return _cachedResolution;
        }
    }

    private static bool UseFluidStretch =>
        PlatformInfo.IsMobilePlatform || PlatformInfo.IsWebPlatform || Settings.ScaleMode != ScaleMode.Integer;

    private static bool IsEmbeddedInEditor =>
#if TOOLS
        Engine.IsEmbeddedInEditor();
#else
        false;
#endif

    public static void Attach(Godot.Window root)
    {
        if (_root == root) return;
        if (_root is not null)
            _root.SizeChanged -= OnWindowSizeChanged;

        _root = root;
        root.SizeChanged += OnWindowSizeChanged;

        if (!string.IsNullOrEmpty(WindowName))
            root.Title = WindowName;

        if (PlatformInfo.IsMobilePlatform)
        {
            Mode = WindowMode.Fullscreen;
            ApplyContentScaleStretch();
            AdaptToDeviceScreen();
            return;
        }

        if (PlatformInfo.IsWebPlatform)
        {
            Mode = GetWindowMode(root);
            ApplyContentScaleStretch();
            AdaptToBrowserWindow();
            return;
        }

        ApplyMinSize();
        ApplyContentScaleStretch();
        if (!IsEmbeddedInEditor && WindowSize != Vector2I.Zero && root.Size != WindowSize)
        {
            root.Size = WindowSize;
            if (!DisplayServerUtils.IsHeadless)
                DisplayServer.WindowSetSize(WindowSize);
        }
        else if (WindowSize == Vector2I.Zero && root.Size is { X: > 0, Y: > 0 })
        {
            WindowSize = root.Size;
        }

        RefreshViewportMetrics(false);
    }

    public static void Detach(Godot.Window root)
    {
        if (_root != root) return;
        _root.SizeChanged -= OnWindowSizeChanged;
        _root = null;
        UpdateCachedResolution();
    }

    public static void Startup()
    {
        SetVsync(Settings.VSync);
        ApplyTitle();
        if (PlatformInfo.IsMobilePlatform)
        {
            Mode = WindowMode.Fullscreen;
            ApplyMode(false);
            AdaptToDeviceScreen();
            return;
        }

        if (PlatformInfo.IsWebPlatform)
        {
            Mode = _root is not null ? GetWindowMode(_root) : WindowMode.Windowed;
            RefreshSafeArea();
            ApplyContentScaleStretch();
            AdaptToBrowserWindow();
            return;
        }

        RefreshSafeArea();
        _ratio = Settings.AspectRatio;
        _ratioInitialized = true;
        WindowScale = _ratio.ClampScale(WindowScale);
        if (Settings.WindowMode != WindowMode.Windowed)
        {
            SetWindowMode(Settings.WindowMode);
            return;
        }

        if (Fullscreen)
        {
            DisableFullscreen();
            return;
        }

        ApplyContentScaleStretch();
        ApplyMinSize();
        Resize();
    }

    /// <summary>
    ///     Sets the active aspect ratio and resizes or notifies listeners as needed.
    /// </summary>
    public static void SetAspectRatio(AspectRatio ratio)
    {
        if (PlatformInfo.IsWebPlatform)
        {
            AdaptToBrowserWindow();
            return;
        }

        _ratio = ratio;
        _ratioInitialized = true;
        ApplyMinSize();
        if (Fullscreen || PlatformInfo.IsMobilePlatform)
        {
            RefreshViewportMetrics();
            return;
        }

        WindowScale = _ratio.ClampScale(WindowScale);
        Resize();
    }

    /// <summary>
    ///     Resizes the game window to match the current resolution and scale factor.
    /// </summary>
    public static void Resize()
    {
        if (PlatformInfo.IsMobilePlatform)
        {
            AdaptToDeviceScreen();
            return;
        }

        if (PlatformInfo.IsWebPlatform)
        {
            AdaptToBrowserWindow();
            return;
        }

        WindowSize = Ratio.GetScaledResolution(WindowScale);
        Godot.Window? root = _root;
        if (root is null)
        {
            UpdateCachedResolution();
            ResolutionChanged?.Invoke();
            return;
        }

        if (!IsEmbeddedInEditor)
        {
            root.Size = WindowSize;
            if (!DisplayServerUtils.IsHeadless)
            {
                DisplayServer.WindowSetSize(WindowSize);
                root.MoveToCenter();
            }
        }

        RefreshViewportMetrics();
    }

    /// <summary>
    ///     Sets the display window presentation mode.
    /// </summary>
    public static void SetWindowMode(WindowMode mode)
    {
        if (PlatformInfo.IsMobilePlatform) return;

        if (PlatformInfo.IsWebPlatform)
        {
            if (mode == WindowMode.Windowed)
                DisableFullscreen();
            else
                EnableFullscreen();
            return;
        }

        if (mode == WindowMode.Windowed)
        {
            DisableFullscreen();
            return;
        }

        Mode = mode;
        ApplyMinSize();
        ApplyMode();
        SetCursorHidden(true);
    }

    /// <summary>
    ///     Toggles the game window to fullscreen mode and hides the cursor.
    /// </summary>
    public static void EnableFullscreen()
    {
        Mode = WindowMode.Fullscreen;
        ApplyMinSize();
        ApplyMode();
        SetCursorHidden(true);
    }

    /// <summary>
    ///     Toggles the game window to normal windowed mode and makes the cursor visible.
    /// </summary>
    public static void DisableFullscreen()
    {
        if (PlatformInfo.IsWebPlatform)
        {
            Mode = WindowMode.Windowed;
            ApplyMode(false);
            SetCursorHidden(false);
            AdaptToBrowserWindow();
            return;
        }

        ExitDesktopFullscreen();
        WindowScale = _ratio.ClampScale(WindowScale);
        Resize();
    }

    public static void ToggleFullscreen()
    {
        if (Fullscreen)
            DisableFullscreen();
        else
            SetWindowMode(WindowMode.Borderless);
    }

    public static void SetScale(int scale)
    {
        if (PlatformInfo.IsMobilePlatform || PlatformInfo.IsWebPlatform) return;

        if (Fullscreen)
            ExitDesktopFullscreen();

        WindowScale = Ratio.ClampScale(scale);
        Resize();
    }

    /// <summary>
    ///     Sets the desktop viewport scaling mode and updates content scale settings.
    /// </summary>
    public static void SetScaleMode(ScaleMode mode)
    {
        Settings.ScaleMode = mode;
        ApplyContentScaleStretch();
        RefreshViewportMetrics();
    }

    public static void SetMinScale() => SetScale(AspectRatio.ScaleMin);

    public static void SetMaxScale() => SetScale(int.MaxValue);

    public static void IncreaseScale() => SetScale(WindowScale + 1);

    public static void DecreaseScale() => SetScale(WindowScale - 1);

    public static void SetVsync(bool enabled)
    {
        Settings.VSync = enabled;
        if (!DisplayServerUtils.IsHeadless)
            DisplayServer.WindowSetVsyncMode(
                enabled ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled);
    }

    public static void SetTitle(string name)
    {
        WindowName = name;
        ApplyTitle();
    }

    public static void SetCursorHidden(bool hidden)
    {
        CursorHidden = hidden;
        if (!DisplayServerUtils.IsHeadless)
            Godot.Input.MouseMode = hidden ? Godot.Input.MouseModeEnum.Hidden : Godot.Input.MouseModeEnum.Visible;
    }

    /// <summary>
    ///     Adapts viewport resolution and aspect ratio to match the active mobile device screen.
    /// </summary>
    public static void AdaptToDeviceScreen()
    {
        Godot.Window? root = _root;
        Vector2I screenSize = root is not null && root.Size is { X: > 0, Y: > 0 }
            ? root.Size
            : DisplayServer.ScreenGetSize();

        if (screenSize.X <= 0 || screenSize.Y <= 0)
            screenSize = AspectRatio.ReferenceResolution * FallbackScreenScale;

        ApplyAdaptiveScreenSize(screenSize, true);
    }

    /// <summary>
    ///     Adapts viewport resolution and aspect ratio to match the active browser window.
    /// </summary>
    public static void AdaptToBrowserWindow()
    {
        Godot.Window? root = _root;
        Vector2I windowSize = ResolveBrowserWindowSize(root);

        if (root is not null && !DisplayServerUtils.IsHeadless && root.Size != windowSize)
            RunSuppressed((root, windowSize), static state => state.root.Size = state.windowSize);

        ApplyAdaptiveScreenSize(windowSize, false);
    }

    /// <summary>
    ///     Computes the Godot root window content scale size for the given window dimensions.
    /// </summary>
    public static Vector2I ComputeContentScaleSize(Vector2I windowSize, bool useFluidStretch) =>
        ComputeContentScaleSize(windowSize, AspectRatio.ReferenceResolution, useFluidStretch);

    /// <summary>
    ///     Computes the Godot root window content scale size for the given window dimensions and base resolution.
    /// </summary>
    public static Vector2I ComputeContentScaleSize(
        Vector2I windowSize,
        Vector2I baseResolution,
        bool useFluidStretch)
    {
        if (useFluidStretch || windowSize.X <= 0 || windowSize.Y <= 0 ||
            (windowSize.X >= baseResolution.X && windowSize.Y >= baseResolution.Y)) return baseResolution;

        return new Vector2I(
            Math.Clamp(windowSize.X, DesktopMinWindowSize.X, baseResolution.X),
            Math.Clamp(windowSize.Y, DesktopMinWindowSize.Y, baseResolution.Y));
    }

    /// <summary>
    ///     Resolves the logical base resolution for <paramref name="ratio" /> on the active desktop display.
    /// </summary>
    public static Vector2I GetTargetMinResolution(AspectRatio ratio)
    {
        if (!ratio.IsAuto) return ratio.MinResolution;

        if (Fullscreen && !DisplayServerUtils.IsHeadless && _root is not null && _root.Size is { X: > 0, Y: > 0 })
            return AspectRatio.ComputeAutoResolution(_root.Size);

        return ratio.MinResolution;
    }

    /// <summary>
    ///     Recomputes <see cref="SafeAreaInsets" /> from the platform display safe area and notifies listeners on change.
    /// </summary>
    public static void RefreshSafeArea() => DisplaySafeArea.Refresh(_root, Resolution);

    /// <summary>
    ///     Polls the attached root window for size, fullscreen, or visible-rect changes that do not emit
    ///     <see cref="Godot.Viewport.SizeChanged" /> under fixed-aspect viewport scaling.
    /// </summary>
    public static void PollWindowState()
    {
        if (_suppressSizeChanged) return;

        Godot.Window? root = _root;
        if (root is null) return;

        if (PlatformInfo.IsMobilePlatform || PlatformInfo.IsWebPlatform)
        {
            if (!DisplayServerUtils.IsHeadless && root.Size != WindowSize)
                OnWindowSizeChanged();
            return;
        }

        bool sizeChanged = root.Size != WindowSize;
        bool fullscreenChanged = !DisplayServerUtils.IsHeadless && !IsEmbeddedInEditor &&
                                 IsWindowFullscreen(root) != Fullscreen;
        var resolutionChanged = false;
        if (!DisplayServerUtils.IsHeadless &&
            root.Size.X >= DesktopMinWindowSize.X &&
            root.Size.Y >= DesktopMinWindowSize.Y)
        {
            Vector2 visible = root.GetVisibleRect().Size;
            if (visible is { X: > 0, Y: > 0 })
                resolutionChanged = !_resolutionCacheValid ||
                                    Mathf.RoundToInt(visible.X) != _cachedResolution.X ||
                                    Mathf.RoundToInt(visible.Y) != _cachedResolution.Y;
        }

        if (sizeChanged || fullscreenChanged || resolutionChanged)
            OnWindowSizeChanged();
    }

    /// <summary>
    ///     Gets the refresh rate of the current monitor in frames per second, defaulting to 60 if unavailable.
    /// </summary>
    public static int GetMonitorRefreshRate()
    {
        if (DisplayServerUtils.IsHeadless) return DefaultRefreshRate;

        int screen = DisplayServer.WindowGetCurrentScreen();
        if (screen < 0) return DefaultRefreshRate;

        float rate = DisplayServer.ScreenGetRefreshRate(screen);
        return float.IsFinite(rate) && rate > 0f ? (int)MathF.Round(rate) : DefaultRefreshRate;
    }

    private static void ApplyAdaptiveScreenSize(Vector2I size, bool applyMinSize)
    {
        WindowSize = size;
        _ratio = AspectRatio.FromSize(size.X, size.Y);
        _ratioInitialized = true;
        WindowScale = Math.Max(AspectRatio.ScaleMin, size.Y / AspectRatio.ReferenceResolution.Y);
        if (applyMinSize)
            ApplyMinSize();
        ApplyContentScaleStretch();
        RefreshViewportMetrics(false);
        RefreshSafeArea();
        ResolutionChanged?.Invoke();
    }

    private static void ExitDesktopFullscreen()
    {
        Mode = WindowMode.Windowed;
        _ratio = Settings.AspectRatio;
        _ratioInitialized = true;
        ApplyMinSize();
        ApplyMode(false);
        SetCursorHidden(false);
    }

    private static void ApplyTitle()
    {
        Godot.Window? root = _root;
        if (root is not null)
            root.Title = WindowName;
        else if (!DisplayServerUtils.IsHeadless && !string.IsNullOrEmpty(WindowName))
            DisplayServer.WindowSetTitle(WindowName);
    }

    private static void ApplyMinSize()
    {
        if (IsEmbeddedInEditor || PlatformInfo.IsMobilePlatform || PlatformInfo.IsWebPlatform) return;

        _root?.MinSize = DesktopMinWindowSize;
        if (!DisplayServerUtils.IsHeadless)
            DisplayServer.WindowSetMinSize(DesktopMinWindowSize);
    }

    private static void OnWindowSizeChanged()
    {
        if (_suppressSizeChanged) return;

        Godot.Window? root = _root;
        if (root is null) return;

        if (PlatformInfo.IsMobilePlatform)
        {
            AdaptToDeviceScreen();
            return;
        }

        if (PlatformInfo.IsWebPlatform)
        {
            Mode = GetWindowMode(root);
            if (!Fullscreen && CursorHidden)
                SetCursorHidden(false);
            AdaptToBrowserWindow();
            return;
        }

        if (!DisplayServerUtils.IsHeadless && !IsEmbeddedInEditor)
        {
            WindowMode windowMode = GetWindowMode(root);
            if (windowMode != Mode)
            {
                bool wasFullscreen = Fullscreen;
                Mode = windowMode;
                if (wasFullscreen != Fullscreen)
                {
                    ApplyMinSize();
                    ApplyContentScaleStretch();
                    SetCursorHidden(Fullscreen);
                }
            }
        }

        switch (Fullscreen)
        {
            case false when root.Size != WindowSize:
            {
                WindowSize = root.Size;
                Vector2I minResolution = GetTargetMinResolution(Ratio);
                int scale = Math.Min(root.Size.X / minResolution.X, root.Size.Y / minResolution.Y);
                WindowScale = Math.Max(AspectRatio.ScaleMin, scale);
                break;
            }
            case true: WindowSize = root.Size; break;
        }

        RefreshViewportMetrics();
    }

    private static void ApplyMode(bool notify = true)
    {
        Godot.Window? root = _root;

        if (!DisplayServerUtils.IsHeadless && !IsEmbeddedInEditor && root is not null)
            root.Mode = Mode switch
            {
                WindowMode.Fullscreen when !PlatformInfo.IsWebPlatform => Godot.Window.ModeEnum.ExclusiveFullscreen,
                WindowMode.Borderless or WindowMode.Fullscreen => Godot.Window.ModeEnum.Fullscreen,
                _ => Godot.Window.ModeEnum.Windowed
            };

        ApplyContentScaleStretch();
        RefreshViewportMetrics(notify);
    }

    private static void RefreshViewportMetrics(bool notify = true)
    {
        ApplyContentScaleSize();
        UpdateCachedResolution();
        if (notify)
            ResolutionChanged?.Invoke();
    }

    private static void UpdateCachedResolution()
    {
        Godot.Window? root = _root;
        Vector2I minResolution = GetTargetMinResolution(Ratio);
        Vector2I minWindowSize = PlatformInfo.IsWebPlatform || PlatformInfo.IsMobilePlatform
            ? Vector2I.One
            : DesktopMinWindowSize;
        if (root is null || DisplayServerUtils.IsHeadless || root.Size.X < minWindowSize.X ||
            root.Size.Y < minWindowSize.Y)
        {
            _cachedResolution = minResolution;
            _resolutionCacheValid = true;
            return;
        }

        Vector2 visible = root.GetVisibleRect().Size;
        _cachedResolution = visible is { X: > 0, Y: > 0 }
            ? new Vector2I(Mathf.RoundToInt(visible.X), Mathf.RoundToInt(visible.Y))
            : minResolution;
        _resolutionCacheValid = true;
    }

    private static void ApplyContentScaleStretch()
    {
        Godot.Window? root = _root;
        if (root is null) return;

        Godot.Window.ContentScaleAspectEnum aspect;
        Godot.Window.ContentScaleStretchEnum stretch;

        if (PlatformInfo.IsMobilePlatform || PlatformInfo.IsWebPlatform)
        {
            aspect = Godot.Window.ContentScaleAspectEnum.Expand;
            stretch = Godot.Window.ContentScaleStretchEnum.Fractional;
        }
        else
        {
            switch (Settings.ScaleMode)
            {
                case ScaleMode.Stretch:
                    aspect = Godot.Window.ContentScaleAspectEnum.Ignore;
                    stretch = Godot.Window.ContentScaleStretchEnum.Fractional;
                    break;

                case ScaleMode.Fit:
                    aspect = Godot.Window.ContentScaleAspectEnum.Keep;
                    stretch = Godot.Window.ContentScaleStretchEnum.Fractional;
                    break;

                default:
                    aspect = Godot.Window.ContentScaleAspectEnum.Keep;
                    stretch = Godot.Window.ContentScaleStretchEnum.Integer;
                    break;
            }
        }

        if (root.ContentScaleAspect == aspect && root.ContentScaleStretch == stretch) return;

        RunSuppressed((root, aspect, stretch), static state =>
        {
            state.root.ContentScaleAspect = state.aspect;
            state.root.ContentScaleStretch = state.stretch;
        });
    }

    private static void ApplyContentScaleSize()
    {
        Godot.Window? root = _root;
        if (root is null || DisplayServerUtils.IsHeadless) return;

        Vector2I baseResolution = PlatformInfo.IsMobilePlatform || PlatformInfo.IsWebPlatform
            ? AspectRatio.ReferenceResolution
            : GetTargetMinResolution(Ratio);
        Vector2I desired = ComputeContentScaleSize(root.Size, baseResolution, UseFluidStretch);
        if (root.ContentScaleSize == desired) return;

        RunSuppressed((root, desired), static state => state.root.ContentScaleSize = state.desired);
    }

    private static void RunSuppressed<TState>(TState state, Action<TState> action)
    {
        _suppressSizeChanged = true;
        try
        {
            action(state);
        }
        finally
        {
            _suppressSizeChanged = false;
        }
    }

    private static WindowMode GetWindowMode(Godot.Window root)
    {
        if (PlatformInfo.IsMobilePlatform || PlatformInfo.IsWebPlatform)
            return IsWindowFullscreen(root) ? WindowMode.Fullscreen : WindowMode.Windowed;

        return root.Mode switch
        {
            Godot.Window.ModeEnum.ExclusiveFullscreen => WindowMode.Fullscreen,
            Godot.Window.ModeEnum.Fullscreen => WindowMode.Borderless,
            _ => WindowMode.Windowed
        };
    }

    private static bool IsWindowFullscreen(Godot.Window root) =>
        root.Mode is Godot.Window.ModeEnum.Fullscreen or Godot.Window.ModeEnum.ExclusiveFullscreen;

    private static Vector2I ResolveBrowserWindowSize(Godot.Window? root)
    {
        if (!DisplayServerUtils.IsHeadless)
        {
            Vector2I displaySize = DisplayServer.WindowGetSize();
            if (displaySize is { X: > 0, Y: > 0 }) return displaySize;
        }

        if (root?.Size is { X: > 0, Y: > 0 }) return root.Size;

        return AspectRatio.ReferenceResolution * FallbackScreenScale;
    }

    /// <summary>
    ///     Occurs when the window resolution or viewport size changes.
    /// </summary>
    public static event Action? ResolutionChanged;

    /// <summary>
    ///     Occurs when the display safe area insets change.
    /// </summary>
    public static event Action? SafeAreaChanged
    {
        add => DisplaySafeArea.Changed += value;
        remove => DisplaySafeArea.Changed -= value;
    }
}
