using Engine.Contracts.Commands;
using Engine.Core.Refusals;
using Engine.Runtime.Modules;
using Engine.Runtime.Settings;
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
    public async Task<CatalogContent> ReadAsync(Guid businessId, Guid siteId, CancellationToken cancel)
    {
        var context = new CommandContext(Guid.Empty, businessId, siteId, Guid.Empty, Guid.Empty, time.GetUtcNow());
        try
        {
            var transaction = await database.BeginReadAsync(businessId, siteId, cancel).ConfigureAwait(false);
            await using (transaction.ConfigureAwait(false))
            {
                var moment = await SiteMoment.ReadForProgramAsync(time, modules, isOnline: true, context, transaction, cancel).ConfigureAwait(false);
                return (await SiteCatalog.ReadAsync(moment, transaction, cancel).ConfigureAwait(false)).Content;
            }
        }
        catch (RefusedException refusal)
        {
            throw new CommandRefusedException(refusal.Code, refusal.Message, refusal);
        }
    }
}
