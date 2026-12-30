namespace App.Site.Printing;

/// <summary>The printers of a site as everyone may see them.</summary>
/// <param name="Printers">Each printer with its state.</param>
/// <param name="Destinations">Where jobs are printed.</param>
/// <param name="Stations">Where receipts are printed.</param>
public sealed record PrinterList(
    IReadOnlyList<PrinterStatus> Printers, IReadOnlyList<DestinationChoice> Destinations, IReadOnlyList<StationLink> Stations);
