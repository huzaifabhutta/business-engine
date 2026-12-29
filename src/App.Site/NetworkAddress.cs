using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace App.Site;

/// <summary>Finds the address that other devices can open.</summary>
internal static class NetworkAddress
{
    /// <summary>Translates where the program listens to an address for the other devices in the network.</summary>
    /// <param name="listening">Where it listens.</param>
    /// <param name="ownAddress">The address of this computer in its network, or null without a network.</param>
    /// <returns>The address to open, or null if only this computer can connect.</returns>
    public static string? Find(Uri listening, string? ownAddress)
    {
        if (listening.IsLoopback) return null;
        var isEverywhere = listening.Host is "0.0.0.0" or "[::]";
        if (isEverywhere && ownAddress is null) return null;
        return new UriBuilder(listening) { Host = isEverywhere ? ownAddress : listening.Host }.Uri.GetLeftPart(UriPartial.Authority);
    }

    /// <summary>
    /// Reads the addresses of this computer in the networks of the building. A router can give it a new one at any time. An address that
    /// the whole internet can reach is left out, because this is only for the building.
    /// </summary>
    /// <returns>The addresses. One with a way to the internet comes first, because that is usually the network of the tablets.</returns>
    public static IReadOnlyList<string> ReadShared() =>
    [
        .. NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
            .Select(n => n.GetIPProperties())
            .OrderByDescending(p => p.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork))
            .SelectMany(p => p.UnicastAddresses).Select(a => a.Address).Where(IsInBuilding).Select(a => a.ToString()).Distinct(),
    ];

    /// <summary>Whether an address belongs to a network of a house, and not to the internet.</summary>
    internal static bool IsInBuilding(IPAddress address) => address.AddressFamily == AddressFamily.InterNetwork
        && address.GetAddressBytes() is [10, ..] or [172, >= 16 and <= 31, ..] or [192, 168, ..];
}
