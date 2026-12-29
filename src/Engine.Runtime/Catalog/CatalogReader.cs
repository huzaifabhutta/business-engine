using Engine.Contracts.Catalog;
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
                return await ReadAsync(moment, transaction, cancel).ConfigureAwait(false);
            }
        }
        catch (RefusedException refusal)
        {
            throw new CommandRefusedException(refusal.Code, refusal.Message, refusal);
        }
    }

    private static async Task<CatalogContent> ReadAsync(SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var active = await transaction.Items.ReadActiveAsync(cancel).ConfigureAwait(false);
        var offers = await moment.Modules.ReadCatalogAsync(moment, transaction, cancel).ConfigureAwait(false)
            ?? new CatalogOffers([], [.. active.Select(i => new CatalogOffer(i.ItemId, null, [new CatalogVariant(null, null, i.Price.Amount)], []))]);
        var (items, soldOut) = (active.ToDictionary(i => i.ItemId), await transaction.Items.ReadSoldOutAsync(moment.Time, cancel).ConfigureAwait(false));

        // A module does not know which items are no longer sold.
        CatalogEntry[] entries =
        [
            .. offers.Offers.Where(o => items.ContainsKey(o.ItemId)).Select(o => new CatalogEntry(
                o.ItemId, items[o.ItemId].Name, o.GroupId, [.. o.Variants.Select(v => v with { IsSoldOut = IsSoldOut(o.ItemId, v.VariantId) })], o.Options)),
        ];
        var used = entries.Select(e => e.GroupId).ToHashSet();
        return new CatalogContent([.. offers.Groups.Where(g => used.Contains(g.GroupId))], entries);

        bool IsSoldOut(Guid itemId, Guid? variantId) => soldOut.Any(s => s.ItemId == itemId && (s.VariantId is null || s.VariantId == variantId));
    }
}
