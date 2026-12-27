using Godot;

namespace Framework.Utilities;

/// <summary>
///     Provides helper utilities for <see cref="DisplayServer" />.
/// </summary>
public static class DisplayServerUtils
{
    private const string HeadlessDriverName = "headless";

    /// <summary>
    ///     Whether the current display server is running in headless mode.
    /// </summary>
    public static bool IsHeadless { get; } = DisplayServer.GetName() == HeadlessDriverName;
}
