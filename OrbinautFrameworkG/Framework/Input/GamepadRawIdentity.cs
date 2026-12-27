namespace Framework.Input;

/// <summary>
///     Raw hardware metadata queried for a single connected gamepad.
/// </summary>
public readonly struct GamepadRawIdentity(int deviceIndex, string guid, string serialNumber, string name)
{
    public int DeviceIndex { get; } = deviceIndex;
    public string Guid { get; } = guid;
    public string SerialNumber { get; } = serialNumber;
    public string Name { get; } = name;
}
