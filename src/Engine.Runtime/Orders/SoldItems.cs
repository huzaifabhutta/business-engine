using Engine.Contracts.Sales;
using Engine.Core.Refusals;
using Engine.Runtime.Items;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Orders;

/// <summary>Looks up the items of the lines that are ordered or sold.</summary>
internal static class SoldItems
{
    public static async Task<Dictionary<Guid, Item>> FindAsync(
        IReadOnlyList<SaleLine> lines, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (lines.DistinctBy(l => l.LineId).Count() != lines.Count)
            throw new RefusedException("sale.line-repeated", "Two lines have the same ID.");

        var items = new Dictionary<Guid, Item>();
        foreach (var line in lines)
        {
            if (!items.TryGetValue(line.ItemId, out var item))
            {
                item = await transaction.Items.FindAsync(line.ItemId, cancel).ConfigureAwait(false)
                    ?? throw new RefusedException("sale.item-unknown", $"{line.Name} is not in the list of items.");
                items.Add(line.ItemId, item);
            }

            // Otherwise a wrong or changed screen could sell something without its tax.
            if (line.TaxCategory != item.TaxCategory)
                throw new RefusedException("sale.tax-category-wrong", $"{line.Name} belongs to the tax category '{item.TaxCategory}'.");
        }

        return items;
    }
}
