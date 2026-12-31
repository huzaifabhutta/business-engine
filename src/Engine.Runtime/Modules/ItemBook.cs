using Engine.Contracts.Items;
using Engine.Contracts.Modules;
using Engine.Contracts.Security;
using Engine.Core.Amounts;
using Engine.Core.Billing;
using Engine.Runtime.Items;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Modules;

/// <summary>Lets a module read items, and save them when its command may change settings. Only during its turn.</summary>
/// <param name="moment">Who sends the command.</param>
/// <param name="transaction">The transaction of the command.</param>
/// <param name="turn">The turn.</param>
/// <param name="canSave">Whether the command changes settings.</param>
internal sealed class ItemBook(SiteMoment moment, IEngineTransaction transaction, ModuleTurn turn, bool canSave) : IItemBook
{
    /// <inheritdoc/>
    public IReadOnlyList<string> TaxCategories { get; } = [.. moment.Settings.TaxRules.Select(r => r.Category).Distinct(StringComparer.Ordinal)];

    /// <inheritdoc/>
    public async Task<IReadOnlyList<ItemInfo>> ReadAsync(CancellationToken cancel) =>
        [.. (await turn.UseAsync(() => transaction.Items.ReadActiveAsync(cancel), cancel).ConfigureAwait(false)).Select(FindItemsHandler.ToInfo)];

    /// <inheritdoc/>
    public async Task SaveAsync(IReadOnlyList<ItemInfo> items, CancellationToken cancel)
    {
        if (!canSave) throw new InvalidOperationException("Only a command that changes settings saves items.");
        moment.Require(EnginePermissions.ManageItems);
        if (items.Count > 0) await turn.UseAsync(() => SaveAllAsync(items, cancel), cancel).ConfigureAwait(false);
    }

    /// <summary>One entry for all of them. Otherwise every screen would read all items again for each.</summary>
    private async Task<int> SaveAllAsync(IReadOnlyList<ItemInfo> items, CancellationToken cancel)
    {
        var (before, after) = (new List<Item>(), new List<Item>());
        foreach (var item in items)
        {
            var saved = await ItemRules.SaveAsync(ToItem(item), moment, transaction, cancel).ConfigureAwait(false);
            if (saved.Before is { } old) before.Add(old);
            after.Add(saved.After);
        }

        await transaction.Events.AddAsync("items.saved", moment, new { items = after }, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(moment.Context, "items.saved", null, new { before, after }, cancel).ConfigureAwait(false);
        return after.Count;
    }

    private static Item ToItem(ItemInfo item) => new(
        item.ItemId, item.Code, item.Name, item.Unit, item.TaxCategory, new Money(item.Price), item.IncludesTax ? PriceBasis.IncludesTax : PriceBasis.ExcludesTax,
        item.IsStockTracked, IsActive: true, item.Attributes);
}
