using Engine.Contracts.Catalog;
using Engine.Contracts.Commands;
using Engine.Core.Billing;
using Engine.Core.Taxes;
using Engine.Runtime.Modules;
using Engine.Runtime.Orders;
using Engine.Runtime.Queries;
using Engine.Runtime.Sales;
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

    /// <summary>Calculates what somebody would pay, exactly as the bill does it later.</summary>
    /// <param name="businessId">The business.</param>
    /// <param name="siteId">The site.</param>
    /// <param name="choices">What they chose, with the prices they saw.</param>
    /// <param name="ids">Gives the lines their IDs, although nobody keeps them.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The totals for both ways of paying.</returns>
    /// <exception cref="CommandRefusedException">Something is no longer offered like this, or the site has no tax rates.</exception>
    public Task<ChoicePrice> PriceAsync(Guid businessId, Guid siteId, IReadOnlyList<CatalogChoice> choices, IIdSource ids, CancellationToken cancel) => PublicQueries.ReadAsync(
        database, time, modules, businessId, siteId,
        async (moment, transaction) =>
        {
            var lines = (await SiteCatalog.ReadAsync(moment, transaction, cancel).ConfigureAwait(false)).CreateLines(choices, ids);
            var items = await SoldItems.FindAsync(lines, transaction, cancel).ConfigureAwait(false);
            var (cash, digital) = (Calculate(PaymentKind.Cash), Calculate(PaymentKind.Digital));
            return new ChoicePrice(cash.Total.Amount, cash.Tax.Amount, digital.Total.Amount, digital.Tax.Amount);

            Bill Calculate(PaymentKind kind) => SaleBill.Calculate(lines, 0, kind, items, moment);
        },
        cancel);
}
