using Engine.Contracts.Commands;
using Engine.Runtime.Modules;
using Engine.Runtime.Queries;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Catalog;

/// <summary>Reads what a site offers, for customers. Nobody is signed in, so it only gives what everyone may see.</summary>
/// <param name="database">The database of the cloud.</param>
/// <param name="time">The clock.</param>
/// <param name="modules">The modules of the program.</param>
public sealed class CatalogReader(IEngineDatabase database, TimeProvider time, ModuleHost modules)
{
    /// <summary>Reads everything that is offered now.</summary>
    /// <param name="businessId">The business.</param>
    /// <param name="siteId">The site.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The offers with their names, and what is sold out.</returns>
    /// <exception cref="CommandRefusedException">There is no such site, or a module failed.</exception>
    public Task<CatalogContent> ReadAsync(Guid businessId, Guid siteId, CancellationToken cancel) => PublicQueries.ReadAsync(
        database, time, modules, businessId, siteId,
        async (moment, transaction) => (await SiteCatalog.ReadAsync(moment, transaction, cancel).ConfigureAwait(false)).Content, cancel);
}
