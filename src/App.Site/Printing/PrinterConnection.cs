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

    /// <summary>Reads an address such as "192.168.1.50" or "192.168.1.50:9100".</summary>
    internal static (string Host, int Port) Read(string address) =>
        address.Split(':') is [var host, var text] && int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var port) && port is > 0 and < 65_536
            ? (host, port) : (address, UsualPort);
}
