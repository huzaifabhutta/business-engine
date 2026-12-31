using System.Globalization;
using Engine.Contracts.Modules;
using Modules.Restaurant.Orders;

namespace Modules.Restaurant.Tables;

/// <summary>The tables of guests who paid and still wait for food, or eat it.</summary>
internal static class PaidTableStore
{
    public const string Structure =
        """
        CREATE TABLE restaurant_paid_tables (
          business_id {id} NOT NULL,
          site_id {id} NOT NULL,
          order_id {id} NOT NULL,
          tables TEXT NOT NULL,
          waiter_id TEXT NULL,
          paid_at TEXT NOT NULL,
          PRIMARY KEY (business_id, site_id, order_id)
        );
        --@ open restaurant_paid_tables
        """;

    /// <summary>Not everybody frees a table. After this time, nobody sits there any more.</summary>
    private static readonly TimeSpan LongestStay = TimeSpan.FromHours(4);

    public static Task<IReadOnlyList<PaidTable>> ReadAsync(DateTimeOffset now, IModuleTables tables, CancellationToken cancel) => tables.QueryAsync(
        "SELECT * FROM restaurant_paid_tables WHERE business_id = @business AND site_id = @site AND paid_at >= @since ORDER BY paid_at, order_id",
        row => new PaidTable(
            row.Id("order_id"), OrderTables.Read(row.Text("tables")), row.TextOrNull("waiter_id") is { } waiter ? Guid.Parse(waiter) : null,
            DateTimeOffset.Parse(row.Text("paid_at"), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal)),
        cancel, ("since", now - LongestStay));

    /// <summary>Adds one, and forgets those that nobody freed.</summary>
    public static async Task AddAsync(PaidTable paid, IModuleTables tables, CancellationToken cancel)
    {
        await tables.ExecuteAsync(
            "DELETE FROM restaurant_paid_tables WHERE business_id = @business AND site_id = @site AND paid_at < @since", cancel, ("since", paid.PaidAt - LongestStay)).ConfigureAwait(false);
        await tables.ExecuteAsync(
            "INSERT INTO restaurant_paid_tables (business_id, site_id, order_id, tables, waiter_id, paid_at) VALUES (@business, @site, @order, @tables, @waiter, @at)",
            cancel, ("order", paid.OrderId), ("tables", OrderTables.Write(paid.TableIds)), ("waiter", paid.WaiterId?.ToString()), ("at", paid.PaidAt)).ConfigureAwait(false);
    }

    public static Task RemoveAsync(Guid orderId, IModuleTables tables, CancellationToken cancel) => tables.ExecuteAsync(
        "DELETE FROM restaurant_paid_tables WHERE business_id = @business AND site_id = @site AND order_id = @order", cancel, ("order", orderId));
}
