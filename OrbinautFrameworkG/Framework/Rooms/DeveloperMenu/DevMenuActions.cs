using System.Globalization;
using Framework.Localization;
using Framework.Network;
using Framework.Player.Enums;
using Framework.Save;
using Framework.Social;
using Framework.Utilities;

namespace Framework.Rooms.DeveloperMenu;

public static class DevMenuActions
{
    private const int SaveSlotCount = 4;
    private const int NoSaveSlot = -1;
    private const int DefaultContinueCount = 3;
    private const int DefaultLifeCount = 3;
    private const int MainMenuStartGameOption = 0;
    private const int MainMenuRoomSelectOption = 1;
    private const int MainMenuSettingsOption = 2;
    private const int MainMenuNetworkOption = 3;
    private const int MainMenuCloseGameOption = 4;

    public static void HandleSelection(DevMenu menu, Game game)
    {
        switch (menu.CategoryId)
        {
            case DevMenu.MainMenuCategoryIndex: HandleMainMenuSelection(menu, game); break;
            case DevMenu.StartGameCategoryIndex: HandleStartGameSelection(menu, game); break;
            case DevMenu.RoomSelectCategoryIndex: HandleRoomSelection(menu); break;
            case DevMenu.Player1CategoryIndex: HandlePlayer1Selection(menu, game); break;
            case DevMenu.Player2CategoryIndex: HandlePlayer2Selection(menu, game); break;
        }
    }

    private static void HandleMainMenuSelection(DevMenu menu, Game game)
    {
        switch (menu.OptionId)
        {
            case MainMenuStartGameOption:
                menu.LoadCategory(DevMenu.StartGameCategoryIndex);
                IList<string> saveEntries = menu.GetCategoryMutableEntries(DevMenu.StartGameCategoryIndex);
                for (var i = 0; i < SaveSlotCount; i++)
                {
                    SaveDataState state = SaveSystem.CheckData(i);
                    string format = state switch
                    {
                        SaveDataState.Clear => Loc.DevMenu.CompletedGame,
                        SaveDataState.Exists => Loc.DevMenu.SavedGame,
                        _ => Loc.DevMenu.SaveSlot
                    };
                    saveEntries[i + 1] = string.Format(CultureInfo.InvariantCulture, format, i);
                }

                break;

            case MainMenuRoomSelectOption:
                if (game.DevMode)
                    menu.LoadCategory(DevMenu.RoomSelectCategoryIndex);
                else
                    game.Audio?.PlaySfx(menu.FailSound);
                break;

            case MainMenuSettingsOption:
                menu.LoadCategory(DevMenu.SettingsCategoryIndex);
                break;

            case MainMenuNetworkOption:
                if (PlatformInfo.SupportsNetworkCoOp)
                    menu.LoadCategory(DevMenu.LanCategoryIndex);
                break;

            case MainMenuCloseGameOption:
                if (!PlatformInfo.IsWebPlatform && !PlatformInfo.IsMobilePlatform)
                {
                    SteamTransport.Shutdown();
                    DiscordRpcSystem.Shutdown();
                    menu.GetTree().Quit();
                }

                break;
        }
    }

    private static void HandleStartGameSelection(DevMenu menu, Game game)
    {
        game.Session.CurrentSaveSlot = menu.OptionId - 1;
        string? newStage = StartLoadGame(game, menu);
        if (newStage is null) return;

        game.Session.GameProgressFlag = 0;
        menu.RoomToLoad = newStage;
        menu.LoadCategory(DevMenu.Player1CategoryIndex);
    }

    private static void HandleRoomSelection(DevMenu menu)
    {
        menu.RoomToLoad = menu.GetRoomScenePath(menu.OptionId);
        Game.Current.Session.CurrentSaveSlot = NoSaveSlot;
        menu.LoadCategory(DevMenu.Player1CategoryIndex);
    }

    private static void HandlePlayer1Selection(DevMenu menu, Game game)
    {
        game.Session.PlayerMain = (PlayerCharacter)menu.OptionId;
        menu.LoadCategory(DevMenu.Player2CategoryIndex);
    }

    private static void HandlePlayer2Selection(DevMenu menu, Game game)
    {
        int count = menu.GetCategoryMutableEntries(DevMenu.Player2CategoryIndex).Count;
        game.Session.PlayerCpu = menu.OptionId == count - 1 ? PlayerCharacter.None : (PlayerCharacter)menu.OptionId;
        game.Session.ContinueCount = DefaultContinueCount;
        game.Session.EmeraldCount = 0;
        game.Session.ScoreCount = 0;
        game.Session.LifeCount = DefaultLifeCount;

        if (game.Session.CurrentSaveSlot >= 0)
            game.SaveData(game.Session.CurrentSaveSlot);

        game.ClearLevelDataAll();
        game.ChangeScene(menu.RoomToLoad);
    }

    private static string? StartLoadGame(Game game, DevMenu menu)
    {
        if (game.Session.CurrentSaveSlot < 0 ||
            SaveSystem.CheckData(game.Session.CurrentSaveSlot) == SaveDataState.Empty)
            return menu.DefaultStageScene;

        game.LoadData(game.Session.CurrentSaveSlot);
        game.ClearLevelDataAll();

        string nextRoom = menu.GetNextRoomForProgress(game.Session.GameProgressFlag);
        game.ChangeScene(nextRoom);

        return null;
    }
}
