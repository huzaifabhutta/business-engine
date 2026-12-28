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

    /// <summary>Reads the address of this computer in its network. A router can give it a new one at any time.</summary>
    /// <returns>The address, or null without a network.</returns>
    public static string? ReadOwn() => NetworkInterface.GetAllNetworkInterfaces()
        .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
        .Select(n => n.GetIPProperties())
        .Where(p => p.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork))
        .SelectMany(p => p.UnicastAddresses)
        .FirstOrDefault(a => a.Address.AddressFamily == AddressFamily.InterNetwork)?.Address.ToString();
}
