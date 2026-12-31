using Engine.Contracts.Orders;
using Engine.Contracts.Sales;
using Engine.Runtime.Items;
using Engine.Storage.Tests;
using Engine.Storage.Tests.Modules.Restaurant;
using Engine.Storage.Tests.Sales;
using Modules.Restaurant.Kitchen;
using Modules.Restaurant.Menu;
using Modules.Restaurant.Orders;
using Modules.Restaurant.Tables;

namespace Modules.Restaurant.Tests;

/// <summary>Many guests pay before they eat. The kitchen has a screen. The tandoor only prints.</summary>
public sealed class PaidTableTests(PostgresServer server)
{
    [Theory]
    [OnEachDatabase]
    public async Task A_table_that_is_paid_before_the_food_was_served_stays_taken_until_somebody_frees_it(DatabaseKind kind)
    {
        await using var diner = await OpenAsync(kind);
        var order = await OrderAsync(diner, [diner.One], diner.Karahi, diner.Full);
        await PayAsync(diner, order);
        var paid = Assert.Single(await diner.Site.AskAsync(new ListPaidTables()));
        Assert.Equal((order.OrderId, diner.One.TableId, diner.Site.User, diner.Site.Time.Now), (paid.OrderId, paid.TableIds.Single(), paid.WaiterId, paid.PaidAt));

        // The kitchen goes on, and the waiter still hears that it is ready.
        await diner.Till.SendAsync(new FinishKitchenTicket(1, true));
        Assert.Equal(order.OrderId, Assert.Single(await diner.Site.AskAsync(new ListUnservedTickets())).OrderId);
        await diner.Till.SendAsync(new ServeTickets([1], true));

        // Now they eat.
        Assert.Single(await diner.Site.AskAsync(new ListPaidTables()));
        Assert.Equal(0, await diner.Till.SendAsync(new FreeTable(diner.Two.TableId)));
        Assert.Equal(1, await diner.Till.SendAsync(new FreeTable(diner.One.TableId)));
        Assert.Empty(await diner.Site.AskAsync(new ListPaidTables()));

        // Somebody else pressed it at the same moment.
        Assert.Equal(0, await diner.Till.SendAsync(new FreeTable(diner.One.TableId)));
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_table_whose_food_was_served_before_the_payment_is_free_at_once(DatabaseKind kind)
    {
        await using var diner = await OpenAsync(kind);
        var served = await OrderAsync(diner, [diner.One], diner.Karahi, diner.Full);
        await diner.Till.SendAsync(new FinishKitchenTicket(1, true));
        await diner.Till.SendAsync(new ServeTickets([1], true));
        await PayAsync(diner, served);

        // Nobody can say what a printer has done.
        await PayAsync(diner, await OrderAsync(diner, [diner.One], diner.Naan, diner.Plain));

        // Nobody marked it as served, but it was ready long ago.
        var forgotten = await OrderAsync(diner, [diner.Two], diner.Karahi, diner.Full);
        await diner.Till.SendAsync(new FinishKitchenTicket(2, true));
        diner.Site.Time.Now += TimeSpan.FromMinutes(16);
        await PayAsync(diner, forgotten);
        Assert.Empty(await diner.Site.AskAsync(new ListPaidTables()));
        Assert.Empty(await diner.Site.AskAsync(new ListUnservedTickets()));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Food_that_was_just_finished_is_still_announced_after_the_invoice_and_the_payment(DatabaseKind kind)
    {
        await using var diner = await OpenAsync(kind);
        var order = await OrderAsync(diner, [diner.One], diner.Karahi, diner.Full);
        await diner.Till.SendAsync(new FinishKitchenTicket(1, true));
        await diner.Till.SendAsync(new IssueInvoice(Sale(order)));
        Assert.Single(await diner.Site.AskAsync(new ListUnservedTickets()));

        // The order itself still holds the table.
        Assert.Empty(await diner.Site.AskAsync(new ListPaidTables()));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Tables_that_were_used_together_are_freed_together(DatabaseKind kind)
    {
        await using var diner = await OpenAsync(kind);
        await PayAsync(diner, await OrderAsync(diner, [diner.One, diner.Two], diner.Karahi, diner.Full));
        Assert.Equal([diner.One.TableId, diner.Two.TableId], Assert.Single(await diner.Site.AskAsync(new ListPaidTables())).TableIds);
        Assert.Equal(1, await diner.Till.SendAsync(new FreeTable(diner.Two.TableId)));
        Assert.Empty(await diner.Site.AskAsync(new ListPaidTables()));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Guests_who_order_and_pay_once_more_after_eating_leave_the_table_free(DatabaseKind kind)
    {
        await using var diner = await OpenAsync(kind);
        await PayAsync(diner, await OrderAsync(diner, [diner.One], diner.Karahi, diner.Full));
        await PayAsync(diner, await OrderAsync(diner, [diner.One], diner.Naan, diner.Plain));

        // Their first order is still in the kitchen.
        Assert.Single(await diner.Site.AskAsync(new ListPaidTables()));
        await diner.Till.SendAsync(new FinishKitchenTicket(1, true));
        await diner.Till.SendAsync(new ServeTickets([1], true));
        await PayAsync(diner, await OrderAsync(diner, [diner.One], diner.Naan, diner.Plain));
        Assert.Empty(await diner.Site.AskAsync(new ListPaidTables()));
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_table_that_nobody_freed_is_free_after_four_hours(DatabaseKind kind)
    {
        await using var diner = await OpenAsync(kind);
        await PayAsync(diner, await OrderAsync(diner, [diner.One], diner.Karahi, diner.Full));
        diner.Site.Time.Now += TimeSpan.FromHours(4);
        Assert.Single(await diner.Site.AskAsync(new ListPaidTables()));
        diner.Site.Time.Now += TimeSpan.FromMinutes(1);
        Assert.Empty(await diner.Site.AskAsync(new ListPaidTables()));
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_paid_table_cannot_be_added_to_other_guests_until_it_is_free(DatabaseKind kind)
    {
        await using var diner = await OpenAsync(kind);
        await PayAsync(diner, await OrderAsync(diner, [diner.Two], diner.Karahi, diner.Full));
        var order = diner.Order(diner.One, Diner.Line(diner.Naan, diner.Plain));
        order = order with { Attributes = new Dictionary<string, string>(order.Attributes!) { [OrderAttributes.Table] = OrderTables.Write([diner.One.TableId, diner.Two.TableId]) } };
        Assert.Equal("The guests of table 2 have paid and are still there. Free the table first.", await diner.ReasonAsync(order));
        await diner.Till.SendAsync(new FreeTable(diner.Two.TableId));
        await diner.Till.SendAsync(new PlaceOrder(order));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Food_to_take_away_that_is_paid_first_stays_known_and_keeps_no_table(DatabaseKind kind)
    {
        await using var diner = await OpenAsync(kind);
        var order = diner.Order(diner.One, Diner.Line(diner.Karahi, diner.Full)) with { Channel = Channels.Takeaway, Attributes = null };
        await diner.Till.SendAsync(new PlaceOrder(order));
        await PayAsync(diner, order);
        var paid = Assert.Single(await diner.Site.AskAsync(new ListPaidTables()));
        Assert.Equal(order.OrderId, paid.OrderId);
        Assert.Empty(paid.TableIds);
        await diner.Till.SendAsync(new PlaceOrder(diner.Order(diner.One, Diner.Line(diner.Naan, diner.Plain))));
    }

    private async Task<Diner> OpenAsync(DatabaseKind kind)
    {
        var diner = await Diner.OpenAsync(kind, server);
        await diner.OpenKitchensAsync();
        return diner;
    }

    private static async Task<OrderDraft> OrderAsync(Diner diner, Table[] tables, Item dish, DishSize size)
    {
        var order = diner.Order(tables[0], Diner.Line(dish, size));
        order = order with { Attributes = new Dictionary<string, string>(order.Attributes!) { [OrderAttributes.Table] = OrderTables.Write(tables.Select(t => t.TableId)) } };
        await diner.Till.SendAsync(new PlaceOrder(order));
        return order;
    }

    private static async Task PayAsync(Diner diner, OrderDraft order) => await diner.Till.SendAsync(new CompleteSale(Sale(order)));

    private static SaleDraft Sale(OrderDraft order) =>
        new(Guid.NewGuid(), order.OrderId, order.Lines, 0, [Till.Pay(PaymentMethod.Cash, order.Lines.Sum(l => l.UnitPrice * l.Quantity) * 1.16m)]);
}
