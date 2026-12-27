namespace Framework.Input;

/// <summary>
///     Describes a currently connected gamepad and its resolved persistent profile identifier.
/// </summary>
public readonly struct ConnectedGamepadInfo(int deviceIndex, string profileId, string name)
{
    public int DeviceIndex { get; } = deviceIndex;
    public string ProfileId { get; } = profileId;
    public string Name { get; } = name;
}
