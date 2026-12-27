using Framework.Network;
using Framework.Save;
using Godot;

namespace Framework.Rooms;

public static class GameSceneNavigator
{
    public static SessionSnapshot? LastSession { get; set; }
    public static int PendingGuiSaveRemainingTicks { get; set; }

    public static void ResetSession(Game? game)
    {
        LastSession = null;
        PendingGuiSaveRemainingTicks = 0;
        SceneLoader.Cancel();
        if (game is null) return;

        game.AllowPause = false;
        game.PauseMenu = null;
    }

    public static void RestartRoom(Game game)
    {
        if (!game.IsInsideTree()) return;

        SceneLoader.Cancel();
        LastSession = SessionSnapshot.Capture(game, string.Empty);
        game.GetTree().ReloadCurrentScene();
    }

    public static void ChangeScene(Game game, string? path, bool preserveSession = true)
    {
        if (string.IsNullOrEmpty(path) || !game.IsInsideTree() || !ResourceLoader.Exists(path)) return;

        if (LanSession.IsActive && IsNonGameplayMenuScene(game, path))
        {
            LanLockstep.SendDisconnectAndAbort(game);
            return;
        }

        if (preserveSession)
        {
            string currentScenePath = game.GetTree().CurrentScene?.SceneFilePath ?? string.Empty;
            LastSession = SessionSnapshot.Capture(game, currentScenePath);
        }
        else
        {
            LastSession = null;
        }

        SceneLoader.ChangeScene(game.GetTree(), path);
    }

    public static void RestartGame(Game game)
    {
        if (LanSession.IsActive)
            LanLockstep.DisconnectSession(game);

        game.Fade.Cancel();
        game.ClearLevelDataAll();
        game.DebugCollision = false;
        if (game.ScreenCount != 1)
            game.ConfigureSplitScreen(1);
        game.SetGameSpeed(Game.GameSpeedDefault);
        SaveSystem.LoadSettings();
        game.SyncAudioVolumes();
        Settings.ApplySimulationRate(game);
        Engine.MaxFps = Settings.TargetFrameRate;
        GameSetup.ApplyTo(game);
        ResetAndChangeScene(game, game.Catalog.BootScene);
    }

    public static void GoToLevelSelect(Game game)
    {
        if (LanSession.IsActive)
            LanLockstep.DisconnectSession(game);

        ResetAndChangeScene(game, game.Catalog.LevelSelectScene);
    }

    public static void GoToDevMenu(Game game)
    {
        if (LanSession.IsActive)
        {
            LanLockstep.SendDisconnectAndAbort(game);
            return;
        }

        ResetAndChangeScene(game, game.Catalog.DevMenuScene);
    }

    public static bool IsMatchingScenePath(string path, string? scenePath) =>
        !string.IsNullOrEmpty(scenePath) &&
        string.Equals(ResourceUid.EnsurePath(path), ResourceUid.EnsurePath(scenePath), StringComparison.Ordinal);

    private static void ResetAndChangeScene(Game game, string? path)
    {
        ResetSession(game);
        ChangeScene(game, path, false);
    }

    private static bool IsNonGameplayMenuScene(Game game, string path) =>
        IsMatchingScenePath(path, game.Catalog.DevMenuScene) ||
        IsMatchingScenePath(path, game.Catalog.StartRoomScene) ||
        IsMatchingScenePath(path, game.Catalog.BootScene);
}
