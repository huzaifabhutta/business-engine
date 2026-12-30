using Engine.Contracts.Modules;

namespace Modules.Restaurant.Reports;

/// <summary>What was known about an order when its invoice was printed, before anyone paid. One order can have several, one after the other.</summary>
internal static class InvoicedOrderStore
{
    public const string Structure =
        """
        CREATE TABLE restaurant_invoiced (
          business_id {id} NOT NULL,
          site_id {id} NOT NULL,
          sale_id {id} NOT NULL,
          order_id {id} NOT NULL,
          business_date TEXT NOT NULL,
          channel TEXT NOT NULL,
          table_name TEXT NULL,
          customer TEXT NULL,
          waiter_id TEXT NULL,
          PRIMARY KEY (business_id, sale_id)
        );
        CREATE INDEX restaurant_invoiced_by_order ON restaurant_invoiced (business_id, order_id);
        --@ protect restaurant_invoiced
        """;

    public static Task AddAsync(PaidOrder order, ModuleContext context, CancellationToken cancel) => context.Tables.ExecuteAsync(
        """
        INSERT INTO restaurant_invoiced (business_id, site_id, sale_id, order_id, business_date, channel, table_name, customer, waiter_id)
        VALUES (@business, @site, @sale, @order, @date, @channel, @table, @customer, @waiter)
        """,
        cancel, ("order", order.OrderId), ("sale", order.SaleId), ("date", context.BusinessDate), ("channel", order.Channel),
        ("table", order.Table), ("customer", order.Customer), ("waiter", order.WaiterId?.ToString()));

    public static async Task<PaidOrder?> FindBySaleAsync(Guid saleId, IModuleTables tables, CancellationToken cancel) =>
        (await tables.QueryAsync(
            "SELECT * FROM restaurant_invoiced WHERE business_id = @business AND sale_id = @sale", PaidOrderStore.Read, cancel, ("sale", saleId))
            .ConfigureAwait(false)).SingleOrDefault();

    /// <summary>Finds an order that is not paid. All its invoices say the same about who sat where, unless they moved in between.</summary>
    public static async Task<PaidOrder?> FindAsync(Guid orderId, IModuleTables tables, CancellationToken cancel) =>
        await tables.QueryAsync(
            "SELECT * FROM restaurant_invoiced WHERE business_id = @business AND order_id = @order ORDER BY business_date DESC, sale_id", PaidOrderStore.Read, cancel,
            ("order", orderId)).ConfigureAwait(false) is [var last, ..] ? last : null;
}
