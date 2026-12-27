using Framework.Save;
using Godot.Collections;
using Array = System.Array;

namespace Framework.Input;

/// <summary>
///     Tracks connected hardware gamepads, resolves persistent profile tables per slot,
///     and notifies listeners on changes.
/// </summary>
public static class GamepadRegistry
{
    public const int NoGamepad = -1;
    private const int UninitializedJoypadsMask = -1;

    private static readonly List<ConnectedGamepadInfo> ConnectedGamepads = [];
    private static readonly InputBindingTable?[] SlotGamepadTables = new InputBindingTable?[InputSystem.SlotCount];

    private static int _connectedJoypadsMask = UninitializedJoypadsMask;
    private static Action? _connectionChanged;

    /// <summary>
    ///     Whether any player slot currently has a connected gamepad.
    /// </summary>
    public static bool HasAnyConnectedSlots => _connectedJoypadsMask != 0;

    /// <summary>
    ///     Returns all currently connected known gamepads with their resolved persistent profile identifiers.
    /// </summary>
    public static IReadOnlyList<ConnectedGamepadInfo> GetConnectedGamepads()
    {
        EnsureTracking();
        return ConnectedGamepads;
    }

    /// <summary>
    ///     Checks whether any hardware gamepad is currently connected.
    /// </summary>
    public static bool HasConnectedGamepad()
    {
        EnsureTracking();
        return ConnectedGamepads.Count > 0;
    }

    /// <summary>
    ///     Determines whether a known hardware gamepad is connected at <paramref name="device" />.
    /// </summary>
    public static bool IsConnected(int device)
    {
        if ((uint)device >= InputSystem.SlotCount) return false;
        EnsureTracking();
        return (_connectedJoypadsMask & (1 << device)) != 0;
    }

    /// <summary>
    ///     Returns the connected hardware device index for <paramref name="slot" />, or <see cref="NoGamepad" />.
    /// </summary>
    public static int GetGamepadIndex(int slot) => IsConnected(slot) ? slot : NoGamepad;

    /// <summary>
    ///     Returns the hardware device name for the gamepad connected at <paramref name="device" />.
    /// </summary>
    public static string GetGamepadName(int device) =>
        !IsConnected(device) ? string.Empty : Godot.Input.GetJoyName(device);

    /// <summary>
    ///     Returns the resolved <see cref="InputBindingTable" /> for <paramref name="device" />.
    /// </summary>
    public static InputBindingTable GetTableForSlot(int device) =>
        ((uint)device < InputSystem.SlotCount ? SlotGamepadTables[device] : null) ?? Settings.Controls.DefaultGamepad;

    /// <summary>
    ///     Ensures initial gamepad enumeration, InputMap synchronisation, and hotplug signal subscription.
    /// </summary>
    public static void EnsureTracking()
    {
        HardwareInputReader.EnsureInputMapSynced();
        if (_connectedJoypadsMask != UninitializedJoypadsMask) return;

        RebuildConnectedGamepads();
        Godot.Input.Singleton.JoyConnectionChanged += OnJoyConnectionChanged;
    }

    /// <summary>
    ///     Refreshes cached per-slot gamepad binding tables after <see cref="Settings.Controls" /> changes.
    /// </summary>
    public static void RefreshSlotTables()
    {
        HardwareInputReader.InvalidateFrameCache();
        if (_connectedJoypadsMask == UninitializedJoypadsMask) return;
        PopulateSlotTables();
    }

    private static void OnJoyConnectionChanged(long device, bool connected)
    {
        int previousMask = _connectedJoypadsMask;
        int previousCount = ConnectedGamepads.Count;
        RebuildConnectedGamepads();

        if (_connectedJoypadsMask != previousMask || ConnectedGamepads.Count != previousCount ||
            device >= 0 || connected)
            _connectionChanged?.Invoke();
    }

    private static void RebuildConnectedGamepads()
    {
        _connectedJoypadsMask = 0;
        ConnectedGamepads.Clear();

        Array<int> connected = Godot.Input.GetConnectedJoypads();
        if (connected.Count == 0)
        {
            PopulateSlotTables();
            return;
        }

        List<GamepadRawIdentity> rawDevices = new(connected.Count);
        foreach (int device in connected)
        {
            if (device < 0 || !Godot.Input.IsJoyKnown(device)) continue;
            if (device < InputSystem.SlotCount)
                _connectedJoypadsMask |= 1 << device;

            rawDevices.Add(GamepadIdentity.QueryHardware(device));
        }

        if (rawDevices.Count == 0)
        {
            PopulateSlotTables();
            return;
        }

        rawDevices.Sort((a, b) => a.DeviceIndex.CompareTo(b.DeviceIndex));
        GamepadRawIdentity[] rawArray = [.. rawDevices];
        var resolvedIds = new string[rawArray.Length];
        GamepadIdentity.ResolveProfileIds(rawArray, resolvedIds);

        for (var i = 0; i < rawArray.Length; i++)
        {
            string profileId = resolvedIds[i];
            var gamepad = new ConnectedGamepadInfo(rawArray[i].DeviceIndex, profileId, rawArray[i].Name);
            ConnectedGamepads.Add(gamepad);
        }

        PopulateSlotTables();
    }

    private static void PopulateSlotTables()
    {
        Array.Clear(SlotGamepadTables);
        foreach (ConnectedGamepadInfo info in ConnectedGamepads)
            if ((uint)info.DeviceIndex < InputSystem.SlotCount)
                SlotGamepadTables[info.DeviceIndex] = Settings.Controls.GetGamepadTable(info.ProfileId);
    }

    /// <summary>
    ///     Occurs after the tracked set of connected hardware gamepads changes.
    /// </summary>
    public static event Action? ConnectionChanged
    {
        add
        {
            EnsureTracking();
            _connectionChanged += value;
        }
        remove => _connectionChanged -= value;
    }
}
