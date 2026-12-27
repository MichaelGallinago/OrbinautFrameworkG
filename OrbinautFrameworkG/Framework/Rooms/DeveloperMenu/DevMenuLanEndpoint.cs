using System.Net;
using System.Net.Sockets;
using Framework.Network;

namespace Framework.Rooms.DeveloperMenu;

/// <summary>
///     Represents a parsed LAN target endpoint or automatic discovery mode.
/// </summary>
public readonly record struct DevMenuLanEndpoint(string Ip, int Port, bool IsAutoLan)
{
    public const string AutoLanText = "AUTO (LAN)";
    private const string LoopbackAddress = "127.0.0.1";
    private const string AutoKeyword = "AUTO";
    private const string LocalhostName = "localhost";
    private const int MinPort = 1;
    private const int MaxPort = 65535;

    public static DevMenuLanEndpoint DefaultLoopback { get; } =
        new(LoopbackAddress, LanSession.DefaultPort, false);

    private static DevMenuLanEndpoint Auto { get; } =
        new(LoopbackAddress, LanSession.DefaultPort, true);

    /// <summary>
    ///     Attempts to parse an endpoint text into IP and port or AutoLAN mode.
    /// </summary>
    public static bool TryParse(string? text, out DevMenuLanEndpoint endpoint)
    {
        endpoint = DefaultLoopback;
        if (string.IsNullOrWhiteSpace(text)) return false;

        string trimmed = text.Trim().Trim('"', '\'');
        if (trimmed.Equals(AutoKeyword, StringComparison.OrdinalIgnoreCase) ||
            trimmed.Equals(AutoLanText, StringComparison.OrdinalIgnoreCase))
        {
            endpoint = Auto;
            return true;
        }

        string host = trimmed;
        int port = LanSession.DefaultPort;
        if (trimmed.Contains(':'))
        {
            int colonIndex = trimmed.LastIndexOf(':');
            host = trimmed[..colonIndex];
            string portText = trimmed[(colonIndex + 1)..];
            if (!int.TryParse(portText, out port) || port is < MinPort or > MaxPort) return false;
        }

        if (host.Equals(LocalhostName, StringComparison.OrdinalIgnoreCase))
        {
            endpoint = new DevMenuLanEndpoint(LoopbackAddress, port, false);
            return true;
        }

        if (!IPAddress.TryParse(host, out IPAddress? address) ||
            address.AddressFamily != AddressFamily.InterNetwork)
            return false;

        endpoint = new DevMenuLanEndpoint(address.ToString(), port, false);
        return true;
    }

    /// <summary>
    ///     Formats the endpoint for display and settings persistence.
    /// </summary>
    public string FormatForStorage() => IsAutoLan ? AutoLanText : $"{Ip}:{Port}";

    /// <summary>
    ///     Resolves an IPEndPoint from the address, or returns false if AutoLAN or resolution fails.
    /// </summary>
    public bool TryResolveEndPoint(out IPEndPoint? endPoint)
    {
        if (!IsAutoLan && IPAddress.TryParse(Ip, out IPAddress? address))
        {
            endPoint = new IPEndPoint(address, Port);
            return true;
        }

        endPoint = null;
        return false;
    }
}
