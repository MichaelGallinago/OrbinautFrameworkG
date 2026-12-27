using System.Globalization;
using System.Text;
using Godot;
using Godot.Collections;

namespace Framework.Input;

/// <summary>
///     Resolves stable INI-safe profile identifiers for connected gamepads using GUID, serial number,
///     and deterministic duplicate suffixes (#2, #3, ...).
/// </summary>
public static class GamepadIdentity
{
    private const string SerialNumberKey = "serial_number";
    private const string UnknownGuid = "UNKNOWN";

    /// <summary>
    ///     Queries hardware metadata for the gamepad at <paramref name="deviceIndex" />.
    /// </summary>
    public static GamepadRawIdentity QueryHardware(int deviceIndex)
    {
        string guid = Godot.Input.GetJoyGuid(deviceIndex) ?? string.Empty;
        string name = Godot.Input.GetJoyName(deviceIndex) ?? string.Empty;
        string serial = string.Empty;

        Dictionary info = Godot.Input.GetJoyInfo(deviceIndex);
        if (info.TryGetValue(SerialNumberKey, out Variant serialVariant))
            serial = serialVariant.AsString();

        return new GamepadRawIdentity(deviceIndex, guid, serial, name);
    }

    /// <summary>
    ///     Resolves unique profile identifiers for connected
    ///     devices ordered by <see cref="GamepadRawIdentity.DeviceIndex" />.
    ///     Duplicate base identifiers receive #2, #3, ... suffixes in device order.
    /// </summary>
    public static void ResolveProfileIds(ReadOnlySpan<GamepadRawIdentity> devices, Span<string> outputIds)
    {
        if (devices.Length == 0) return;

        Span<int> order = stackalloc int[devices.Length];
        for (var i = 0; i < devices.Length; i++)
            order[i] = i;

        for (var i = 1; i < order.Length; i++)
        {
            int current = order[i];
            int j = i - 1;
            while (j >= 0 && devices[order[j]].DeviceIndex > devices[current].DeviceIndex)
            {
                order[j + 1] = order[j];
                j--;
            }

            order[j + 1] = current;
        }

        System.Collections.Generic.Dictionary<string, int> counts = new(StringComparer.Ordinal);
        foreach (int idx in order)
        {
            string baseId = BuildBaseId(devices[idx]);
            counts.TryGetValue(baseId, out int seen);
            seen++;
            counts[baseId] = seen;

            outputIds[idx] = seen == 1
                ? baseId
                : $"{baseId}#{seen.ToString(CultureInfo.InvariantCulture)}";
        }
    }

    private static string BuildBaseId(GamepadRawIdentity identity)
    {
        string guid = SanitizeToken(identity.Guid);
        if (guid.Length == 0)
            guid = SanitizeToken(identity.Name);
        if (guid.Length == 0)
            guid = UnknownGuid;

        string serial = SanitizeToken(identity.SerialNumber);
        return serial.Length > 0 ? $"{guid}_{serial}" : guid;
    }

    private static string SanitizeToken(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;

        StringBuilder builder = new(raw.Length);
        foreach (char ch in raw.Trim())
            if (char.IsLetterOrDigit(ch) || ch is '-' or '_')
                builder.Append(ch);

        return builder.ToString();
    }
}
