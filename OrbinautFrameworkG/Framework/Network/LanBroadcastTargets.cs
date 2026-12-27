using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace Framework.Network;

/// <summary>
///     Resolves IPv4 directed subnet broadcast endpoints alongside the limited broadcast address.
/// </summary>
public static class LanBroadcastTargets
{
    private const int Ipv4ByteCount = 4;
    private const byte LoopbackFirstOctet = 127;

    /// <summary>
    ///     Resolves unique IPv4 broadcast endpoints for the specified UDP port across active network interfaces.
    /// </summary>
    /// <param name="port">The destination UDP port.</param>
    /// <returns>An array of unique broadcast endpoints always containing <see cref="IPAddress.Broadcast" />.</returns>
    public static IPEndPoint[] Resolve(int port)
    {
        var targets = new List<IPEndPoint>();

        try
        {
            NetworkInterface[] interfaces = NetworkInterface.GetAllNetworkInterfaces();
            foreach (NetworkInterface networkInterface in interfaces)
                AddInterfaceBroadcastTargets(networkInterface, port, targets);
        }
        catch (Exception exception)
        {
            _ = exception;
        }

        AddUniqueTarget(targets, new IPEndPoint(IPAddress.Broadcast, port));
        return targets.ToArray();
    }

    /// <summary>
    ///     Computes the IPv4 directed broadcast address for a given unicast address and subnet mask.
    /// </summary>
    /// <param name="address">The local IPv4 unicast address.</param>
    /// <param name="mask">The IPv4 subnet mask.</param>
    /// <param name="broadcastAddress">The computed directed broadcast address when successful.</param>
    /// <returns>
    ///     <c>true</c> if a valid non-loopback directed broadcast address was computed; otherwise, <c>false</c>.
    /// </returns>
    public static bool TryComputeDirectedBroadcast(
        IPAddress? address,
        IPAddress? mask,
        out IPAddress? broadcastAddress)
    {
        broadcastAddress = null;
        if (address is null || mask is null) return false;
        if (address.AddressFamily != AddressFamily.InterNetwork ||
            mask.AddressFamily != AddressFamily.InterNetwork)
            return false;

        Span<byte> addressBytes = stackalloc byte[Ipv4ByteCount];
        Span<byte> maskBytes = stackalloc byte[Ipv4ByteCount];
        if (!address.TryWriteBytes(addressBytes, out int addressLen) || addressLen != Ipv4ByteCount) return false;
        if (!mask.TryWriteBytes(maskBytes, out int maskLen) || maskLen != Ipv4ByteCount) return false;

        if (!IsUsableSubnetMask(maskBytes)) return false;

        Span<byte> broadcastBytes = stackalloc byte[Ipv4ByteCount];
        for (var i = 0; i < Ipv4ByteCount; i++)
            broadcastBytes[i] = (byte)(addressBytes[i] | ~maskBytes[i]);

        if (broadcastBytes[0] == LoopbackFirstOctet) return false;

        broadcastAddress = new IPAddress(broadcastBytes);
        return true;
    }

    private static void AddInterfaceBroadcastTargets(
        NetworkInterface nic,
        int port,
        List<IPEndPoint> targets)
    {
        if (nic.OperationalStatus != OperationalStatus.Up ||
            nic.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
            !nic.Supports(NetworkInterfaceComponent.IPv4)) return;

        UnicastIPAddressInformationCollection unicastAddresses = nic.GetIPProperties().UnicastAddresses;
        foreach (UnicastIPAddressInformation unicast in unicastAddresses)
        {
            if (!TryComputeDirectedBroadcast(unicast.Address, unicast.IPv4Mask, out IPAddress? broadcastAddress) ||
                broadcastAddress is null) continue;

            AddUniqueTarget(targets, new IPEndPoint(broadcastAddress, port));
        }
    }

    private static bool IsUsableSubnetMask(ReadOnlySpan<byte> maskBytes)
    {
        var allZero = true;
        var allOnes = true;
        for (var i = 0; i < Ipv4ByteCount; i++)
        {
            if (maskBytes[i] != 0) allZero = false;
            if (maskBytes[i] != byte.MaxValue) allOnes = false;
        }

        return !allZero && !allOnes;
    }

    private static void AddUniqueTarget(List<IPEndPoint> targets, IPEndPoint candidate)
    {
        foreach (IPEndPoint target in targets)
            if (target.Equals(candidate))
                return;

        targets.Add(candidate);
    }
}
