using Engine.Contracts.Security;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace App.Site.Printing;

/// <summary>Answers <see cref="ReadPrinters"/>. Everyone may ask, because whoever stands next to a printer can help it.</summary>
/// <param name="printing">Knows the printers.</param>
internal sealed class ReadPrintersHandler(SitePrinting printing) : QueryHandler<ReadPrinters, PrinterList>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.Everyone;

    /// <inheritdoc/>
    protected override Task<PrinterList> HandleAsync(ReadPrinters query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var (settings, problems) = (printing.Settings, printing.Problems);
        return Task.FromResult(new PrinterList(
            [.. settings.Printers.Select(p => new PrinterStatus(p.Name, p.Address, p.Paper, problems.TryGetValue(p.Name, out var problem) ? problem : null))],
            [.. settings.Destinations.Select(d => new DestinationChoice(d.Destination, d.Printer))], settings.Stations));
    }
}
