using Engine.Contracts.Security;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace App.Site.Printing;

/// <summary>Answers <see cref="FindPrinters"/>.</summary>
/// <param name="search">Looks for them.</param>
internal sealed class FindPrintersHandler(PrinterSearch search) : QueryHandler<FindPrinters, IReadOnlyList<FoundPrinter>>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ManageDevices;

    /// <inheritdoc/>
    protected override Task<IReadOnlyList<FoundPrinter>> HandleAsync(FindPrinters query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel) =>
        search.FindAsync(cancel);
}
