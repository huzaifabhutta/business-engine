using App.Desk.Words;
using App.Site.Printing;

namespace App.Desk.Control;

/// <summary>Says where a printer is and what it does.</summary>
internal static class PrinterWords
{
    /// <summary>What stands before the name of a printer that the main computer knows.</summary>
    public const string Local = "local:";

    /// <summary>Where it is.</summary>
    /// <param name="words">The words.</param>
    /// <param name="address">Its address.</param>
    public static string Place(DeskWords words, string address) => address.StartsWith(Local, StringComparison.Ordinal)
        ? words["printers.at-this-computer", ("name", Isolate(words, address[Local.Length..]))] : words["printers.on-network", ("address", Isolate(words, address))];

    /// <summary>Everything that comes out there, or that nothing does.</summary>
    /// <param name="words">The words.</param>
    /// <param name="printer">The name of the printer.</param>
    /// <param name="all">What is printed where.</param>
    /// <param name="deviceName">Names a device.</param>
    public static string Uses(DeskWords words, string printer, PrinterList all, Func<Guid, string?> deviceName)
    {
        var stations = all.Stations.Where(s => s.Printer == printer).Select(s => deviceName(s.DeviceId)).OfType<string>().ToArray();
        string[] uses =
        [
            .. stations.Length > 0 ? [words["printers.receipts-of", ("name", string.Join(words.IsRightToLeft ? "، " : ", ", stations))]] : Array.Empty<string>(),
            .. all.Destinations.Where(d => d.Printer == printer).Select(d => d.Destination),
        ];
        return uses.Length == 0 ? words["printers.prints-nothing"] : string.Join(" · ", uses);
    }

    /// <summary>Between Urdu words, a name of a printer still reads from left to right.</summary>
    private static string Isolate(DeskWords words, string text) => words.IsRightToLeft ? $"\u2066{text}\u2069" : text;
}
