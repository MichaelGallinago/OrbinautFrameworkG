namespace Framework.Rooms.DeveloperMenu;

/// <summary>
///     Tracks the interaction mode inside <see cref="DevMenuControls" />.
/// </summary>
public enum DevMenuControlsMode : byte
{
    Navigate = 0,
    CellPopup = 1,
    Listening = 2
}
