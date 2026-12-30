using Engine.Contracts.Commands;

namespace App.Site.Printing;

/// <summary>Changes the printers of this computer. What is not named is not used any more.</summary>
/// <param name="Printers">Each printer once.</param>
/// <param name="Destinations">Where jobs are printed.</param>
/// <param name="Stations">Where receipts are printed.</param>
public sealed record SavePrinters(
    IReadOnlyList<LinkedPrinter> Printers, IReadOnlyList<DestinationChoice> Destinations, IReadOnlyList<StationLink> Stations) : ICommand<bool>;
