using Engine.Contracts.Security;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Catalog;

/// <summary>Answers <see cref="ReadCatalog"/>.</summary>
public sealed class ReadCatalogHandler : QueryHandler<ReadCatalog, CatalogContent>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.TakeOrders;

    /// <inheritdoc/>
    protected override async Task<CatalogContent> HandleAsync(ReadCatalog query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel) =>
        (await SiteCatalog.ReadAsync(moment, transaction, cancel).ConfigureAwait(false)).Content;
}
