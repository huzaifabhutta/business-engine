using App.Printing.Printers;
using Engine.Contracts.Security;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace App.Site.Printing;

/// <summary>Answers <see cref="ListLocalPrinters"/>.</summary>
/// <param name="spooler">Knows the printers, or null if nothing does.</param>
internal sealed class ListLocalPrintersHandler(ISpooler? spooler) : QueryHandler<ListLocalPrinters, IReadOnlyList<string>>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ManageDevices;

    /// <inheritdoc/>
    protected override Task<IReadOnlyList<string>> HandleAsync(ListLocalPrinters query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel) =>
        Task.FromResult<IReadOnlyList<string>>([.. (spooler?.List() ?? []).Order(StringComparer.CurrentCultureIgnoreCase)]);
}
