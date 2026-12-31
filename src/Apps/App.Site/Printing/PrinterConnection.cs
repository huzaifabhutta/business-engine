using System.Globalization;
using App.Printing.Printers;

namespace App.Site.Printing;

/// <summary>Reaches printers over the network of the site, or by the name that this computer gives them.</summary>
internal static class PrinterConnection
{
    /// <summary>What stands before the name of a printer that has no network address.</summary>
    internal const string Local = "local:";

    /// <summary>Where receipt printers listen.</summary>
    internal const int UsualPort = 9100;

    /// <summary>Makes a connection. Nothing is sent yet.</summary>
    /// <param name="printer">The printer.</param>
    /// <param name="spooler">Knows the printers of this computer, or null if nothing does. Then they are off.</param>
    public static IPrinter Create(LinkedPrinter printer, ISpooler? spooler)
    {
        if (spooler is not null && IsLocal(printer.Address)) return new SpooledPrinter(spooler, printer.Address[Local.Length..], PrinterPatience.Usual);
        var (host, port) = Read(printer.Address);
        return new NetworkPrinter(host, port, PrinterPatience.Usual);
    }

    /// <summary>Whether something can be the address of a printer. Whether one is there is only known when it is tried.</summary>
    internal static bool IsAddress(string address) =>
        IsLocal(address) ? !string.IsNullOrWhiteSpace(address[Local.Length..]) : Read(address).Host is var host && Uri.CheckHostName(host) is UriHostNameType.IPv4 or UriHostNameType.Dns;

    /// <summary>Whether this computer reaches the printer by a name.</summary>
    internal static bool IsLocal(string address) => address.StartsWith(Local, StringComparison.Ordinal);

    /// <summary>Reads an address such as "192.168.1.50" or "192.168.1.50:9100".</summary>
    internal static (string Host, int Port) Read(string address) =>
        address.Split(':') is [var host, var text] && int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var port) && port is > 0 and < 65_536
            ? (host, port) : (address, UsualPort);
}
