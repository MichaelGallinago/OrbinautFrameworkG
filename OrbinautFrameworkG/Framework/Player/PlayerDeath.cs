using Framework.Camera;
using Framework.Core;
using Framework.Fade;
using Framework.Player.Enums;
using Framework.Rooms;
using GuiGameOver = Framework.Objects.Gui.GuiGameOver;

namespace Framework.Player;

public static class PlayerDeath
{
    private const int BaseBound = 32;
    private const int CameraVisibleOffset = 276;
    private const int RestartTimer = 60;
    private const int FrameLimit = 36000;

    public static void Update(PlayerNode player)
    {
        switch (player.DeathState)
        {
            case DeathState.Wait: UpdateWait(player); break;
            case DeathState.Restart: UpdateRestart(player); break;
            case DeathState.GameOver: break;
        }
    }

    public static bool OnFadeDeathRestart()
    {
        Game game = Game.Current;
        if (game.IsBgmPlaying()) return false;

        game.ClearLevelData();
        game.RestartRoom();
        return true;
    }

    private static void UpdateWait(PlayerNode player)
    {
        Game game = Game.Current;

        ViewData? viewData = player.ViewDataReference;
        var cameraY = 0f;
        var cameraHeight = 0f;
        var bottomBound = 0f;

        if (viewData is not null)
        {
            View? view = Room.Current.GetView(viewData.Index);
            if (view is not null)
            {
                cameraY = view.FinalY;
                cameraHeight = view.Height;
            }

            bottomBound = viewData.BottomBound;
        }

        float positionY = (int)MathF.Floor(player.Position.Y);

        if (player.AirTimer == 0)
        {
            if (positionY < cameraY + cameraHeight + CameraVisibleOffset) return;

            if (player.PlayerIndex == 0)
                game.SetState(GameState.StopObjects);
        }

        float bound = BaseBound + (game.Rules.PlayerPhysics < PhysicsSet.S3 ? bottomBound : cameraY + cameraHeight);

        if (positionY < bound) return;

        if (player.PlayerIndex == 0)
        {
            game.Stage.GuiHud?.StopTimer();

            if (--game.Session.LifeCount > 0 && game.FrameCounter < FrameLimit)
            {
                player.DeathState = DeathState.Restart;
                player.RestartTimer = RestartTimer;
            }
            else
            {
                player.DeathState = DeathState.GameOver;
                Room.Current.SpawnObject<GuiGameOver>(player.GameOverPrefab, 0f, 0f);
            }
        }
        else
        {
            player.Respawn();
        }
    }

    private static void UpdateRestart(PlayerNode player)
    {
        Game game = Game.Current;

        if (!game.AdvanceBaseStep || player.RestartTimer <= 0 || --player.RestartTimer != 0) return;
        game.Audio?.StopBgm(1f);
        game.Fade.PerformBlack(FadeDirection.Out, 1, OnFadeDeathRestart);
    }
}
