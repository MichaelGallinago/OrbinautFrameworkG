using Framework.Culling;
using Framework.Network;
using Framework.Window;
using Godot;

namespace Framework.Camera;

/// <summary>
///     Manages viewport layout and split-screen configurations for multi-view rendering.
/// </summary>
public static class GameViewportManager
{
    /// <summary>
    ///     Configures viewport sizes, positions, and visibility for split-screen rendering.
    /// </summary>
    /// <param name="views">The views registered in the game.</param>
    /// <param name="screenCount">The number of screens to display.</param>
    public static void ConfigureSplitScreen(ReadOnlySpan<View?> views, int screenCount)
    {
        (int standardWidth, int standardHeight) = WindowManager.Resolution;

        switch (screenCount)
        {
            case <= 1:
                views[0]?.Edit(standardWidth, standardHeight, standardWidth, standardHeight, 0, 0);
                for (var i = 1; i < CullingConstants.ViewCount; i++)
                    views[i]?.Visible = false;
                break;

            case 2:
                int halfHeight = standardHeight / 2;
                views[0]?.Edit(standardWidth, halfHeight, standardWidth, halfHeight, 0, 0);
                views[1]?.Edit(standardWidth, halfHeight, standardWidth, halfHeight, 0, halfHeight);
                for (var i = 2; i < CullingConstants.ViewCount; i++)
                    views[i]?.Visible = false;
                break;

            case >= 3:
                int quadWidth = standardWidth / 2;
                int quadHeight = standardHeight / 2;
                views[0]?.Edit(quadWidth, quadHeight, quadWidth, quadHeight, 0, 0);
                views[1]?.Edit(quadWidth, quadHeight, quadWidth, quadHeight, quadWidth, 0);
                views[2]?.Edit(quadWidth, quadHeight, quadWidth, quadHeight, 0, quadHeight);
                views[3]?.Edit(quadWidth, quadHeight, quadWidth, quadHeight, quadWidth, quadHeight);
                break;
        }

        for (var i = 0; i < CullingConstants.ViewCount; i++)
        {
            View? view = views[i];
            if (view is null) continue;
            if (view.Visible)
                view.SetCameraPosition();
            view.UpdateViewportState();
        }
    }

    /// <summary>
    ///     Configures individual full-screen rendering for a local player while keeping all active players' views
    ///     active for camera tracking and world culling determinism.
    /// </summary>
    /// <param name="views">The array of views registered in the game.</param>
    /// <param name="localPlayerIndex">The index of the player whose screen should be displayed.</param>
    /// <param name="playerCount">The total number of active players in the session.</param>
    public static void ConfigureLanScreens(ReadOnlySpan<View?> views, int localPlayerIndex, int playerCount)
    {
        for (var i = 0; i < CullingConstants.ViewCount; i++)
        {
            Vector2I size = LanSession.GetSlotViewSizeVector(i);
            ConfigureLanScreen(views, localPlayerIndex, playerCount, i, size.X, size.Y);
        }
    }

    private static void ConfigureLanScreen(
        ReadOnlySpan<View?> views,
        int localPlayerIndex,
        int playerCount,
        int index,
        int standardWidth,
        int standardHeight)
    {
        View? view = views[index];
        if (view is null) return;

        if (index < playerCount)
        {
            view.RenderEnabled = index == localPlayerIndex;
            view.Edit(standardWidth, standardHeight, standardWidth, standardHeight, 0, 0);
            view.Visible = true;
            view.SetCameraPosition();
        }
        else
        {
            view.RenderEnabled = false;
            view.Visible = false;
        }

        view.UpdateViewportState();
    }
}
