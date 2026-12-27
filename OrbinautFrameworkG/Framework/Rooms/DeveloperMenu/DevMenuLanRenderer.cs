using Framework.Localization;
using Framework.Network;
using Framework.Player.Enums;
using Godot;

namespace Framework.Rooms.DeveloperMenu;

/// <summary>
///     Draws player slots and local connection labels for the DevMenu network lobby.
/// </summary>
public static class DevMenuLanRenderer
{
    private const float LanSlotsOffsetY = 72f;
    private const float LanSlotIconSize = 16f;
    private const float CharacterPortraitStepX = 48f;
    private const float LanSlotSpacingX = 24f;
    private const float PlayerLabelOffsetY = -3f;
    private const float YouLabelOffsetY = 9f;

    /// <summary>
    ///     Determines whether the lobby should render only the centred local player slot instead of all four slots.
    /// </summary>
    public static bool ShouldDrawSingleLocalSlot() =>
        LanSession.Role == LanRole.Client &&
        LanSession.State != LanState.Connected &&
        LanSession.State != LanState.InGame;

    public static void DrawLanSlots(
        DevMenu menu,
        Texture2D hudAtlas,
        Texture2D ringTexture,
        float viewWidth,
        float menuTopY)
    {
        float slotsY = menuTopY + LanSlotsOffsetY;

        if (ShouldDrawSingleLocalSlot())
        {
            float slotX = MathF.Floor((viewWidth - LanSlotIconSize) * 0.5f);
            PlayerCharacter character = LanSession.GetSlotCharacter(LanSession.LocalPlayerIndex);
            DrawCharacterPortrait(menu, hudAtlas, character, slotX, slotsY);
            float baselineY = slotsY + LanSlotIconSize + YouLabelOffsetY;
            DrawCenteredSlotLabel(menu, Loc.DevMenu.You, slotX, baselineY, DevMenu.ColorSelected);
            return;
        }

        const int slotCount = LanSession.MaxPlayers;
        const float totalWidth = slotCount * LanSlotIconSize + (slotCount - 1) * LanSlotSpacingX;
        float startX = MathF.Floor((viewWidth - totalWidth) * 0.5f);

        for (var i = 0; i < slotCount; i++)
        {
            float slotX = startX + i * (LanSlotIconSize + LanSlotSpacingX);
            bool isConnected = LanSession.IsSlotConnected(i);

            if (isConnected)
                DrawCharacterPortrait(menu, hudAtlas, LanSession.GetSlotCharacter(i), slotX, slotsY);
            else
                menu.DrawTextureRectRegion(
                    ringTexture,
                    new Rect2(slotX, slotsY, LanSlotIconSize, LanSlotIconSize),
                    new Rect2(0f, 0f, LanSlotIconSize, LanSlotIconSize));

            Color labelColor = isConnected ? DevMenu.ColorSelected : DevMenu.ColorUnselected;
            DrawCenteredSlotLabel(menu, $"P{i + 1}", slotX, slotsY + PlayerLabelOffsetY, labelColor);

            if (!isConnected || LanSession.Role == LanRole.None || LanSession.LocalPlayerIndex != i) continue;
            float baselineY = slotsY + LanSlotIconSize + YouLabelOffsetY;
            DrawCenteredSlotLabel(menu, Loc.DevMenu.You, slotX, baselineY, DevMenu.ColorSelected);
        }
    }

    private static void DrawCharacterPortrait(
        DevMenu menu,
        Texture2D hudAtlas,
        PlayerCharacter character,
        float slotX,
        float slotsY) =>
        menu.DrawTextureRectRegion(
            hudAtlas,
            new Rect2(slotX, slotsY, LanSlotIconSize, LanSlotIconSize),
            new Rect2((int)character * CharacterPortraitStepX, 0f, LanSlotIconSize, LanSlotIconSize));

    private static void DrawCenteredSlotLabel(
        DevMenu menu,
        string label,
        float slotX,
        float baselineY,
        Color color)
    {
        Font font = menu.SystemFont;
        float labelWidth = font.GetStringSize(label, fontSize: DevMenu.FontSize).X;
        float labelX = MathF.Floor(slotX + (LanSlotIconSize - labelWidth) * 0.5f);
        var pos = new Vector2(labelX, baselineY);
        menu.DrawString(font, pos, label, HorizontalAlignment.Left, -1, DevMenu.FontSize, color);
    }
}
