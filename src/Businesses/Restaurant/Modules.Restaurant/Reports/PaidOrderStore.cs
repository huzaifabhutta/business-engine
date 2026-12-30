using Engine.Contracts.Modules;

namespace Modules.Restaurant.Reports;

/// <summary>The paid orders, for receipts and reports.</summary>
internal static class PaidOrderStore
{
    public const string Structure =
        """
        CREATE TABLE restaurant_paid (
          business_id {id} NOT NULL,
          site_id {id} NOT NULL,
          order_id {id} NOT NULL,
          sale_id {id} NOT NULL,
          business_date TEXT NOT NULL,
          channel TEXT NOT NULL,
          table_name TEXT NULL,
          customer TEXT NULL,
          waiter_id TEXT NULL,
          PRIMARY KEY (business_id, order_id)
        );
        CREATE INDEX restaurant_paid_by_sale ON restaurant_paid (business_id, sale_id);
        CREATE INDEX restaurant_paid_by_date ON restaurant_paid (business_id, business_date);
        --@ protect restaurant_paid
        """;

    public static Task AddAsync(PaidOrder order, ModuleContext context, CancellationToken cancel) => context.Tables.ExecuteAsync(
        """
        INSERT INTO restaurant_paid (business_id, site_id, order_id, sale_id, business_date, channel, table_name, customer, waiter_id)
        VALUES (@business, @site, @order, @sale, @date, @channel, @table, @customer, @waiter)
        """,
        cancel, ("order", order.OrderId), ("sale", order.SaleId), ("date", context.BusinessDate), ("channel", order.Channel),
        ("table", order.Table), ("customer", order.Customer), ("waiter", order.WaiterId?.ToString()));

    public static async Task<PaidOrder?> FindBySaleAsync(Guid saleId, IModuleTables tables, CancellationToken cancel) =>
        (await tables.QueryAsync("SELECT * FROM restaurant_paid WHERE business_id = @business AND sale_id = @sale", Read, cancel, ("sale", saleId))
            .ConfigureAwait(false)).SingleOrDefault();

    public static async Task<PaidOrder?> FindAsync(Guid orderId, IModuleTables tables, CancellationToken cancel) =>
        (await tables.QueryAsync("SELECT * FROM restaurant_paid WHERE business_id = @business AND order_id = @order", Read, cancel, ("order", orderId))
            .ConfigureAwait(false)).SingleOrDefault();

    public static Task<IReadOnlyList<PaidOrder>> ReadAsync(DateOnly from, DateOnly to, IModuleTables tables, CancellationToken cancel) => tables.QueryAsync(
        "SELECT * FROM restaurant_paid WHERE business_id = @business AND business_date >= @from AND business_date <= @to", Read, cancel, ("from", from), ("to", to));

    internal static PaidOrder Read(IModuleRow row) => new(
        row.Id("order_id"), row.Id("sale_id"), row.Text("channel"), row.TextOrNull("table_name"), row.TextOrNull("customer"),
        row.TextOrNull("waiter_id") is { } waiter ? Guid.Parse(waiter) : null);
}
