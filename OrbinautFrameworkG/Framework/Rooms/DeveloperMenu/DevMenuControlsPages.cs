using System.Globalization;
using Framework.Input;
using Framework.Localization;
using Framework.Utilities;

namespace Framework.Rooms.DeveloperMenu;

/// <summary>
///     Builds device pages and resolves or resets binding tables for the developer menu controls submenu.
/// </summary>
public static class DevMenuControlsPages
{
    /// <summary>
    ///     Rebuilds <paramref name="pages" /> from the current platform and connected gamepads,
    ///     returning the preserved or clamped page index.
    /// </summary>
    public static int Rebuild(List<DevMenuControlsPage> pages, int currentPageIndex)
    {
        string? previousProfileId = pages.Count > 0 && currentPageIndex < pages.Count
            ? pages[currentPageIndex].ProfileId
            : null;
        DevMenuControlsDeviceKind? previousKind = pages.Count > 0 && currentPageIndex < pages.Count
            ? pages[currentPageIndex].DeviceKind
            : null;

        pages.Clear();

        if (!PlatformInfo.IsMobilePlatform)
        {
            pages.Add(new DevMenuControlsPage(
                DevMenuControlsDeviceKind.Keyboard,
                -1,
                null,
                Loc.DevMenuControls.DeviceKeyboard,
                string.Empty,
                true));

            pages.Add(new DevMenuControlsPage(
                DevMenuControlsDeviceKind.Mouse,
                -1,
                null,
                Loc.DevMenuControls.DeviceMouse,
                string.Empty,
                true));
        }

        IReadOnlyList<ConnectedGamepadInfo> gamepads = InputSystem.GetConnectedGamepads();
        if (gamepads.Count == 0)
        {
            pages.Add(new DevMenuControlsPage(
                DevMenuControlsDeviceKind.Gamepad,
                -1,
                null,
                Loc.DevMenuControls.DeviceGamepad,
                string.Empty,
                false));
        }
        else if (gamepads.Count == 1)
        {
            ConnectedGamepadInfo pad = gamepads[0];
            pages.Add(new DevMenuControlsPage(
                DevMenuControlsDeviceKind.Gamepad,
                pad.DeviceIndex,
                pad.ProfileId,
                Loc.DevMenuControls.DeviceGamepad,
                pad.Name,
                true));
        }
        else
        {
            for (var i = 0; i < gamepads.Count; i++)
            {
                ConnectedGamepadInfo pad = gamepads[i];
                var title = string.Format(
                    CultureInfo.InvariantCulture,
                    Loc.DevMenuControls.DeviceGamepadIndexFormat,
                    i + 1);
                pages.Add(new DevMenuControlsPage(
                    DevMenuControlsDeviceKind.Gamepad,
                    pad.DeviceIndex,
                    pad.ProfileId,
                    title,
                    pad.Name,
                    true));
            }
        }

        return RestoreSelectedPage(pages, currentPageIndex, previousKind, previousProfileId);
    }

    /// <summary>
    ///     Returns the editable <see cref="InputBindingTable" /> for the selected page in <paramref name="draft" />.
    /// </summary>
    public static InputBindingTable GetTable(
        ControlBindingsProfile draft,
        IReadOnlyList<DevMenuControlsPage> pages,
        int pageIndex)
    {
        if (pages.Count == 0) return draft.DefaultGamepad;

        DevMenuControlsPage page = pages[pageIndex];
        return page.DeviceKind switch
        {
            DevMenuControlsDeviceKind.Keyboard => draft.Keyboard,
            DevMenuControlsDeviceKind.Mouse => draft.Mouse,
            _ => draft.GetOrCreateGamepadTable(page.ProfileId)
        };
    }

    /// <summary>
    ///     Resets the bindings on the selected page in <paramref name="draft" /> back to defaults.
    /// </summary>
    public static void ResetPageToDefault(
        ControlBindingsProfile draft,
        IReadOnlyList<DevMenuControlsPage> pages,
        int pageIndex)
    {
        if (pages.Count == 0) return;

        DevMenuControlsPage page = pages[pageIndex];
        switch (page.DeviceKind)
        {
            case DevMenuControlsDeviceKind.Keyboard: draft.ResetKeyboard(); break;
            case DevMenuControlsDeviceKind.Mouse: draft.ResetMouse(); break;
            default: draft.ResetGamepad(page.ProfileId); break;
        }
    }

    private static int RestoreSelectedPage(
        IReadOnlyList<DevMenuControlsPage> pages,
        int currentPageIndex,
        DevMenuControlsDeviceKind? previousKind,
        string? previousProfileId)
    {
        if (pages.Count == 0) return 0;

        if (previousKind is not null)
            for (var i = 0; i < pages.Count; i++)
            {
                DevMenuControlsPage page = pages[i];
                if (page.DeviceKind != previousKind.Value) continue;
                if (previousKind.Value != DevMenuControlsDeviceKind.Gamepad ||
                    page.ProfileId == previousProfileId) return i;
            }

        return Math.Clamp(currentPageIndex, 0, pages.Count - 1);
    }
}
