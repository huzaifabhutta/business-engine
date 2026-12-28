using System.Text.Json;
using Engine.Runtime.Json;
using Engine.Runtime.Orders;
using Engine.Runtime.Storage;
using Engine.Storage.Sql;

namespace Engine.Storage.Stores;

internal sealed class SqlOrderStore(SqlScope scope) : IOrderStore
{
    public Task SaveAsync(Order order, CancellationToken cancel) => scope.Session.ExecuteAsync(
        """
        INSERT INTO orders (order_id, business_id, site_id, status, is_open, sale_id, version, placed_at, order_json)
        VALUES (@id, @business, @site, @status, @open, @sale, @version, @placed, @json)
        ON CONFLICT (order_id) DO UPDATE SET status = excluded.status, is_open = excluded.is_open, sale_id = excluded.sale_id,
          version = excluded.version, order_json = excluded.order_json
        """,
        cancel, ("id", order.Content.OrderId), ("business", scope.BusinessId), ("site", scope.SiteId), ("status", order.Status.ToString()),
        ("open", order.IsOpen ? 1L : 0L), ("sale", order.SaleId), ("version", (long)order.Version), ("placed", SqlText.From(order.PlacedAt)),
        ("json", JsonSerializer.Serialize(order, EngineJson.Options)));

    public async Task<Order?> FindAsync(Guid orderId, CancellationToken cancel) =>
        (await ReadWhereAsync("order_id = @id", cancel, ("id", orderId)).ConfigureAwait(false)).SingleOrDefault();

    public async Task<IReadOnlyList<Order>> ReadOpenAsync(CancellationToken cancel) =>
        await ReadWhereAsync("is_open = 1", cancel).ConfigureAwait(false);

    private Task<List<Order>> ReadWhereAsync(string condition, CancellationToken cancel, params (string, object?)[] values) => scope.Session.QueryAsync(
        $"SELECT order_json FROM orders WHERE business_id = @business AND site_id = @site AND {condition} ORDER BY placed_at, order_id",
        r => JsonSerializer.Deserialize<Order>(r.GetString(0), EngineJson.Options)!,
        cancel, [("business", scope.BusinessId), ("site", scope.SiteId), .. values]);
}
