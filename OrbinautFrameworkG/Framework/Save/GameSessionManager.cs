using Framework.Objects.Gui;
using Framework.Rooms;

namespace Framework.Save;

/// <summary>
///     Coordinates saving, loading, and save indicator notifications across scene transitions.
/// </summary>
public static class GameSessionManager
{
    public static void LoadData(Game game, int slot)
    {
        if (slot < 0 || !SaveSystem.LoadData(slot)) return;

        SaveSystem.Current.ApplyTo(game.Session);
    }

    public static void SaveData(Game game, int slot)
    {
        if (slot < 0) return;

        SaveSystem.Current = Save.SaveData.FromSession(game.Session);
        SaveSystem.SaveData(slot);
        SpawnSaveIndicator(game);
    }

    public static void SaveSettings(Game game)
    {
        SaveSystem.SaveSettings();
        SpawnSaveIndicator(game);
    }

    private static void SpawnSaveIndicator(Game game)
    {
        if (Room.HasCurrent)
        {
            Room.Current.SpawnObject<GuiSave>(game.Catalog.SavePrefab, 0, 0);
        }
        else if (game.IsInsideTree())
        {
            GuiSave? icon = game.Catalog.SavePrefab.Instantiate<GuiSave>();
            if (icon is not null)
                game.AddChild(icon);
        }
    }
}
