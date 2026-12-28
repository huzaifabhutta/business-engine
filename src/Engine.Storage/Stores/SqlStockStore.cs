using Engine.Core.Amounts;
using Engine.Runtime.Stock;
using Engine.Runtime.Storage;
using Engine.Storage.Sql;

namespace Engine.Storage.Stores;

internal sealed class SqlStockStore(SqlScope scope) : IStockStore
{
    public Task AddAsync(StockEntry entry, CancellationToken cancel) => scope.Session.ExecuteAsync(
        """
        INSERT INTO stock_entries (entry_id, business_id, site_id, item_id, variant_id, stock_tag, location, change_thousandths, kind, reason,
          document_id, occurred_at, business_date, user_id)
        VALUES (@entry, @business, @site, @item, @variant, @tag, @location, @change, @kind, @reason, @document, @at, @date, @user)
        """,
        cancel, [.. scope.NewEntry(entry.Stamp), ("item", entry.ItemId), ("variant", entry.VariantId), ("tag", entry.StockTag),
        ("location", entry.Location), ("change", SqlAmounts.ToThousandths(entry.Change)), ("kind", entry.Kind.ToString()),
        ("reason", entry.Reason), ("document", entry.DocumentId)]);

    public async Task<Quantity> CountAsync(Guid itemId, CancellationToken cancel) => (await scope.Session.QueryAsync(
        $"SELECT {SqlAmounts.Sum("change_thousandths")} FROM stock_entries WHERE business_id = @business AND site_id = @site AND item_id = @item",
        r => SqlAmounts.ToQuantity(r.GetInt64(0)), cancel, ("business", scope.BusinessId), ("site", scope.SiteId), ("item", itemId))
        .ConfigureAwait(false)).Single();
}
