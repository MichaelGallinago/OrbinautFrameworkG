using System.Globalization;
using Framework.Localization;
using Framework.Network;
using Framework.Utilities;

namespace Framework.Rooms.DeveloperMenu;

/// <summary>
///     Builds the category definitions for <see cref="DevMenu" />.
/// </summary>
public static class DevMenuCategoryFactory
{
    public static List<MenuCategory> CreateCategories() =>
    [
        CreateMainMenuCategory(),
        CreateStartGameCategory(),
        CreateRoomSelectCategory(),
        CreateSettingsCategory(),
        CreatePlayer1SelectCategory(),
        CreatePlayer2SelectCategory(),
        CreateLanLobbyCategory(),
        CreateControlsCategory()
    ];

    private static MenuCategory CreateMainMenuCategory()
    {
        var title = $"{Loc.DevMenu.MainMenuTitle}\n{Loc.DevMenu.MainMenuSubtitle}";
        string[] entries;
        if (PlatformInfo.IsWebPlatform)
            entries = [Loc.DevMenu.StartGame, Loc.DevMenu.RoomSelect, Loc.DevMenu.Settings];
        else if (PlatformInfo.IsMobilePlatform)
            entries = [Loc.DevMenu.StartGame, Loc.DevMenu.RoomSelect, Loc.DevMenu.Settings, Loc.DevMenu.NetworkCoOp];
        else
            entries =
            [
                Loc.DevMenu.StartGame,
                Loc.DevMenu.RoomSelect,
                Loc.DevMenu.Settings,
                Loc.DevMenu.NetworkCoOp,
                Loc.DevMenu.CloseGame
            ];

        return new MenuCategory(title, entries);
    }

    private static MenuCategory CreateStartGameCategory() => new(
        $"{Loc.DevMenu.StartGameTitle}\n{Loc.DevMenu.StartGameHint}",
        Loc.DevMenu.NoSave,
        string.Format(CultureInfo.InvariantCulture, Loc.DevMenu.SaveSlot, 0),
        string.Format(CultureInfo.InvariantCulture, Loc.DevMenu.SaveSlot, 1),
        string.Format(CultureInfo.InvariantCulture, Loc.DevMenu.SaveSlot, 2),
        string.Format(CultureInfo.InvariantCulture, Loc.DevMenu.SaveSlot, 3));

    private static MenuCategory CreateRoomSelectCategory() => new(
        Loc.DevMenu.RoomSelectTitle,
        "RM_LEVEL_SELECT",
        "RM_STAGE_TEMPLATE",
        "RM_STAGE_GHZ_1",
        "RM_STAGE_EHZ_1",
        "RM_STAGE_TSZ",
        "RM_BONUS",
        "RM_SPECIAL",
        "RM_CONTINUE",
        "RM_DEV_MENU");

    private static MenuCategory CreateSettingsCategory() =>
        new(Loc.DevMenu.SettingsTitle, DevMenuSettings.CreateDefaultEntries());

    private static MenuCategory CreatePlayer1SelectCategory() => new(
        Loc.DevMenu.Player1SelectTitle,
        Loc.Character.Sonic,
        Loc.Character.Tails,
        Loc.Character.Knuckles,
        Loc.Character.Amy);

    private static MenuCategory CreatePlayer2SelectCategory() => new(
        Loc.DevMenu.Player2SelectTitle,
        Loc.Character.Sonic,
        Loc.Character.Tails,
        Loc.Character.Knuckles,
        Loc.Character.Amy,
        Loc.DevMenu.NoPlayer2);

    private static MenuCategory CreateLanLobbyCategory()
    {
        string[] entries = PlatformInfo.SupportsSteamCoOp
            ?
            [
                Loc.DevMenuLan.ModeLan,
                Loc.DevMenuLan.RoleHost,
                string.Format(CultureInfo.InvariantCulture, Loc.DevMenuLan.CharacterFormat, Loc.Character.Sonic),
                string.Format(CultureInfo.InvariantCulture, Loc.DevMenuLan.StageFormat, "RM_STAGE_GHZ_1"),
                string.Format(CultureInfo.InvariantCulture, Loc.DevMenuLan.PortFormat, LanSession.DefaultPort),
                Loc.DevMenuLan.StatusIdle,
                Loc.DevMenuLan.StartHost
            ]
            :
            [
                Loc.DevMenuLan.RoleHost,
                string.Format(CultureInfo.InvariantCulture, Loc.DevMenuLan.CharacterFormat, Loc.Character.Sonic),
                string.Format(CultureInfo.InvariantCulture, Loc.DevMenuLan.StageFormat, "RM_STAGE_GHZ_1"),
                string.Format(CultureInfo.InvariantCulture, Loc.DevMenuLan.PortFormat, LanSession.DefaultPort),
                Loc.DevMenuLan.StatusIdle,
                Loc.DevMenuLan.StartHost
            ];

        return new MenuCategory(Loc.DevMenu.LanLobbyTitle, entries);
    }

    private static MenuCategory CreateControlsCategory() => new(Loc.DevMenuControls.Title);
}
