namespace Framework.Window;

/// <summary>
///     Logical viewport insets (in pixels) representing the unobstructed display safe area.
/// </summary>
public readonly record struct SafeAreaInsets(int Left, int Top, int Right, int Bottom)
{
    /// <summary>
    ///     Zero insets when the entire viewport is unobstructed.
    /// </summary>
    public static SafeAreaInsets Zero => default;
}
