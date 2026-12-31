using Engine.Contracts.Jobs;
using Engine.Contracts.Orders;
using Engine.Contracts.Receipts;
using Engine.Contracts.Reports;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Storage.Tests;
using Engine.Storage.Tests.Modules.Restaurant;
using Engine.Storage.Tests.Sales;
using Modules.Restaurant.Kitchen;
using Modules.Restaurant.Orders;
using Modules.Restaurant.Tables;

namespace Modules.Restaurant.Tests;

/// <summary>Guests who sit at several tables that stand together.</summary>
public sealed class SharedTableTests(PostgresServer server)
{
    private static readonly DateOnly Today = new(2026, 12, 28);

    [Theory]
    [OnEachDatabase]
    public async Task An_order_takes_tables_gives_them_back_moves_and_frees_all_of_them_when_it_is_paid(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        var (three, four) = (await AddTableAsync(diner, "3"), await AddTableAsync(diner, "4"));
        var order = At(diner.Order(diner.One, Diner.Line(diner.Naan, diner.Plain)), diner.One, diner.Two);
        await diner.Till.SendAsync(new PlaceOrder(order));
        Assert.Equal(2, await diner.Till.SendAsync(new ChangeOrder(At(order, diner.One, diner.Two, three), 1)));
        Assert.Equal(3, await diner.Till.SendAsync(new ChangeOrder(At(order, three, diner.Two), 2)));
        Assert.Equal(4, await diner.Till.SendAsync(new ChangeOrder(At(order, four), 3)));
        Assert.Equal(5, await diner.Till.SendAsync(new ChangeOrder(At(order, four, diner.One), 4)));

        // Whoever comes next cannot get one of them as a further table, until these guests paid.
        var next = diner.Order(diner.Two, Diner.Line(diner.Naan, diner.Plain));
        await diner.Till.SendAsync(new PlaceOrder(next));
        Assert.Equal("Table 1 is occupied. Merge the orders instead.", await diner.ReasonAsync(At(next, diner.Two, diner.One), 1));
        Assert.Equal("Table 4 is occupied. Merge the orders instead.", await diner.ReasonAsync(At(diner.Order(three, Diner.Line(diner.Naan, diner.Plain)), three, four)));
        await diner.Till.SendAsync(new CompleteSale(Till.SaleOf(At(order, four, diner.One), Till.Pay(PaymentMethod.Cash, 46.40m))));
        Assert.Equal(2, await diner.Till.SendAsync(new ChangeOrder(At(next, diner.Two, diner.One, four), 1)));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Separate_bills_of_the_same_guests_do_not_keep_them_from_another_table(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        var three = await AddTableAsync(diner, "3");
        var (one, other) = (diner.Order(diner.One, Diner.Line(diner.Naan, diner.Plain)), diner.Order(diner.One, Diner.Line(diner.Naan, diner.Plain)));
        await diner.Till.SendAsync(new PlaceOrder(one));
        await diner.Till.SendAsync(new PlaceOrder(other));
        Assert.Equal(2, await diner.Till.SendAsync(new ChangeOrder(At(one, diner.One, three), 1)));
        Assert.Equal(2, await diner.Till.SendAsync(new ChangeOrder(At(other, diner.One, three), 1)));
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_list_with_a_table_twice_an_unknown_one_or_something_else_is_refused(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        var order = diner.Order(diner.One, Diner.Line(diner.Naan, diner.Plain));
        foreach (var wrong in new[] { $"{diner.One.TableId},{diner.One.TableId}", $"{diner.One.TableId},{Guid.NewGuid()}", $"{diner.One.TableId},", $"{diner.One.TableId},x", string.Empty })
            Assert.Equal("This table no longer exists.", await diner.ReasonAsync(order with { Attributes = new Dictionary<string, string>(order.Attributes!) { [OrderAttributes.Table] = wrong } }));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Tickets_receipts_and_reports_name_all_tables(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        var (kitchen, _) = await diner.OpenKitchensAsync();
        var order = At(diner.Order(diner.One, Diner.Line(diner.Karahi, diner.Full), Diner.Line(diner.Naan, diner.Plain)), diner.One, diner.Two);
        await diner.Till.SendAsync(new PlaceOrder(order));
        Assert.Equal("1 + 2", Assert.Single(await diner.Site.AskAsync(new ListKitchenTickets(kitchen.PlaceId))).Guests.Table);
        Assert.Equal("Table 1 + 2", Assert.Single(await diner.Site.AskAsync(new ListWaitingJobs("Tandoor"))).Content.Title);

        // Whoever cooks must know where the food goes now.
        await diner.Till.SendAsync(new ChangeOrder(At(order, diner.Two), 1));
        Assert.Contains((await diner.Site.AskAsync(new ListWaitingJobs("Tandoor"))).Select(j => j.Content.Title), t => t.EndsWith("Table 1 + 2 → Table 2", StringComparison.Ordinal));
        await diner.Till.SendAsync(new ChangeOrder(At(order, diner.Two, diner.One), 2));
        var total = 1_800m + 40;
        var sale = await diner.Till.SendAsync(new CompleteSale(Till.SaleOf(At(order, diner.Two, diner.One), Till.Pay(PaymentMethod.Cash, total * 1.16m))));
        Assert.Equal([new("Table", "2 + 1")], (await diner.Till.SendAsync(new IssueReceipt(sale.SaleId, ReceiptMedium.Digital))).Notes);

        diner.Site.Role = StaffRole.Manager;
        var report = await diner.Site.AskAsync(new RunReport("restaurant.sales-by-table", [diner.Site.Site], Today, Today));
        Assert.Contains("2 + 1", string.Join('|', Assert.Single(report.Rows)), StringComparison.Ordinal);
    }

    private static OrderDraft At(OrderDraft order, params Table[] tables) =>
        order with { Attributes = new Dictionary<string, string>(order.Attributes!) { [OrderAttributes.Table] = OrderTables.Write(tables.Select(t => t.TableId)) } };

    private static async Task<Table> AddTableAsync(Diner diner, string name)
    {
        var (role, table) = (diner.Site.Role, new Table(Guid.NewGuid(), diner.One.AreaId, name, 4, true));
        diner.Site.Role = StaffRole.Owner;
        await diner.Till.SendAsync(new SaveTable(table));
        diner.Site.Role = role;
        return table;
    }
}
