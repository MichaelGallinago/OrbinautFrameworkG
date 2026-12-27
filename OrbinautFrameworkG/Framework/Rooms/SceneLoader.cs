using Framework.Save;
using Godot;

namespace Framework.Rooms;

/// <summary>
///     Provides asynchronous, multithreaded scene loading using Godot's worker thread pool.
/// </summary>
public static class SceneLoader
{
    public static bool IsLoading => TargetScenePath is not null;
    public static string? TargetScenePath { get; private set; }

    /// <summary>
    ///     Requests loading <paramref name="scenePath" />, using Godot's worker threads when
    ///     <see cref="Settings.ThreadedSceneLoading" /> is enabled and falling back to synchronous loading on failure.
    /// </summary>
    public static void ChangeScene(SceneTree tree, string scenePath, bool useSubThreads = true)
    {
        if (string.IsNullOrEmpty(scenePath)) return;

        if (!Settings.ThreadedSceneLoading)
        {
            tree.ChangeSceneToFile(scenePath);
            return;
        }

        TargetScenePath = scenePath;
        Error error = ResourceLoader.LoadThreadedRequest(scenePath, useSubThreads: useSubThreads);
        if (error == Error.Ok) return;

        TargetScenePath = null;
        tree.ChangeSceneToFile(scenePath);
    }

    /// <summary>
    ///     Polls threaded load status and switches <paramref name="tree" /> to the loaded scene (or falls back to synchronous
    ///     load on failure); returns <c>true</c> if a switch occurred.
    /// </summary>
    public static bool Poll(SceneTree tree)
    {
        if (TargetScenePath is null) return false;

        ResourceLoader.ThreadLoadStatus status = ResourceLoader.LoadThreadedGetStatus(TargetScenePath);
        switch (status)
        {
            case ResourceLoader.ThreadLoadStatus.Loaded:
                var scene = (PackedScene)ResourceLoader.LoadThreadedGet(TargetScenePath);
                TargetScenePath = null;
                tree.ChangeSceneToPacked(scene);
                return true;
            case ResourceLoader.ThreadLoadStatus.InProgress:
                return false;
            default:
                string fallbackPath = TargetScenePath;
                TargetScenePath = null;
                tree.ChangeSceneToFile(fallbackPath);
                return true;
        }
    }

    public static void Cancel() => TargetScenePath = null;
}
