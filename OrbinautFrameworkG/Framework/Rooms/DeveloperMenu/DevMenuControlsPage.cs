namespace Framework.Rooms.DeveloperMenu;

/// <summary>
///     Describes a single device page displayed in the developer menu controls screen.
/// </summary>
public readonly struct DevMenuControlsPage(
    DevMenuControlsDeviceKind deviceKind,
    int deviceIndex,
    string? profileId,
    string displayTitle,
    string hardwareName,
    bool isConnected)
{
    public DevMenuControlsDeviceKind DeviceKind { get; } = deviceKind;
    public int DeviceIndex { get; } = deviceIndex;
    public string? ProfileId { get; } = profileId;
    public string DisplayTitle { get; } = displayTitle;
    public string HardwareName { get; } = hardwareName;
    public bool IsConnected { get; } = isConnected;
}
