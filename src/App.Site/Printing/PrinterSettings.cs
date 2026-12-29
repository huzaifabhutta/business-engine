namespace App.Site.Printing;

/// <summary>Which printers this computer uses, and for what. They belong to the computer and not to the business.</summary>
/// <param name="Printers">Each printer once.</param>
/// <param name="Destinations">Where jobs are printed.</param>
/// <param name="Stations">Where receipts are printed.</param>
public sealed record PrinterSettings(
    IReadOnlyList<LinkedPrinter> Printers, IReadOnlyList<DestinationLink> Destinations, IReadOnlyList<StationLink> Stations)
{
    /// <summary>No printers at all.</summary>
    public static PrinterSettings None { get; } = new([], [], []);
}
