using System.Globalization;
using App.Printing.Printers;

namespace App.Site.Printing;

/// <summary>Reaches printers over the network of the site.</summary>
internal static class PrinterConnection
{
    private const int UsualPort = 9100;

    /// <summary>Makes a connection. Nothing is sent yet.</summary>
    public static IPrinter Create(LinkedPrinter printer)
    {
        var (host, port) = Read(printer.Address);
        return new NetworkPrinter(host, port, PrinterPatience.Usual);
    }

    /// <summary>Whether something can be the address of a printer. Whether one is there is only known when it is tried.</summary>
    internal static bool IsAddress(string address) =>
        Read(address).Host is var host && Uri.CheckHostName(host) is UriHostNameType.IPv4 or UriHostNameType.Dns;

    /// <summary>Reads an address such as "192.168.1.50" or "192.168.1.50:9100".</summary>
    internal static (string Host, int Port) Read(string address) =>
        address.Split(':') is [var host, var text] && int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var port) && port is > 0 and < 65_536
            ? (host, port) : (address, UsualPort);
}
