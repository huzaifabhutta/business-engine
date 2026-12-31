using Engine.Contracts.Orders;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Storage.Tests;
using Engine.Storage.Tests.Modules.Restaurant;
using Engine.Storage.Tests.Sales;
using Modules.Restaurant.Kitchen;
using Modules.Restaurant.Tables;

namespace Modules.Restaurant.Tests;

/// <summary>What is finished waits until somebody brought it to the guests. The kitchen has a screen. The tandoor only prints, so nobody hears of it.</summary>
public sealed class ServingTests(PostgresServer server)
{
    [Theory]
    [OnEachDatabase]
    public async Task What_is_finished_waits_until_it_was_served(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        await diner.OpenKitchensAsync();
        await OrderAsync(diner, diner.One);
        await OrderAsync(diner, diner.Two);
        Assert.Equal([(1, "making"), (2, "making")], await WaitingAsync(diner));
        Assert.Equal("restaurant.ticket-not-ready", await diner.Till.RefusalAsync(new ServeTickets([1], true)));

        await diner.Till.SendAsync(new FinishKitchenTicket(1, true));
        Assert.Equal([(1, "finished"), (2, "making")], await WaitingAsync(diner));
        Assert.Equal(1, await diner.Till.SendAsync(new ServeTickets([1, 1], true)));
        Assert.Equal([(2, "making")], await WaitingAsync(diner));

        // Pressed by mistake, first by the waiter and then by the kitchen.
        await diner.Till.SendAsync(new ServeTickets([1], false));
        Assert.Equal([(1, "finished"), (2, "making")], await WaitingAsync(diner));
        await diner.Till.SendAsync(new ServeTickets([1], true));
        await diner.Till.SendAsync(new FinishKitchenTicket(1, false));
        Assert.Equal([(1, "making"), (2, "making")], await WaitingAsync(diner));
    }

    [Theory]
    [OnEachDatabase]
    public async Task One_ticket_that_is_not_finished_changes_none_of_the_others(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        await diner.OpenKitchensAsync();
        await OrderAsync(diner, diner.One);
        await OrderAsync(diner, diner.Two);
        await diner.Till.SendAsync(new FinishKitchenTicket(1, true));
        Assert.Equal("restaurant.ticket-not-ready", await diner.Till.RefusalAsync(new ServeTickets([1, 2], true)));
        Assert.Equal([(1, "finished"), (2, "making")], await WaitingAsync(diner));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Finished_food_follows_guests_to_another_table(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        await diner.OpenKitchensAsync();
        var order = await OrderAsync(diner, diner.One);
        await diner.Till.SendAsync(new FinishKitchenTicket(1, true));
        await diner.Till.SendAsync(new ChangeOrder(order with { Attributes = diner.Order(diner.Two).Attributes }, 1));
        Assert.Equal("2", Assert.Single(await diner.Site.AskAsync(new ListUnservedTickets())).Guests.Table);
    }

    [Theory]
    [OnEachDatabase]
    public async Task What_guests_ate_long_before_their_invoice_or_what_was_cancelled_does_not_wait(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        diner.Site.Role = StaffRole.Manager;
        await diner.OpenKitchensAsync();
        var (invoiced, cancelled) = (await OrderAsync(diner, diner.One), await OrderAsync(diner, diner.Two));
        await diner.Till.SendAsync(new FinishKitchenTicket(1, true));
        diner.Site.Time.Now += TimeSpan.FromMinutes(16);
        await diner.Till.SendAsync(new FinishKitchenTicket(2, true));
        await diner.Till.SendAsync(new IssueInvoice(new SaleDraft(Guid.NewGuid(), invoiced.OrderId, invoiced.Lines, 0, [Till.Pay(PaymentMethod.Cash, 2_134.40m)])));
        Assert.Equal([(2, "finished")], await WaitingAsync(diner));

        // The kitchen still hears that it has to stop, but that is nothing to serve.
        await diner.Till.SendAsync(new ChangeFulfilment(cancelled.OrderId, FulfilmentStatus.Cancelled, null, "Guests left"));
        Assert.Empty(await WaitingAsync(diner));
        await diner.Till.SendAsync(new FinishKitchenTicket(3, true));
        Assert.Empty(await WaitingAsync(diner));
    }

    [Theory]
    [OnEachDatabase]
    public async Task What_nobody_marked_as_served_does_not_wait_for_ever(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        await diner.OpenKitchensAsync();
        await OrderAsync(diner, diner.One);
        await diner.Till.SendAsync(new FinishKitchenTicket(1, true));
        diner.Site.Time.Now += TimeSpan.FromHours(4);
        Assert.Single(await WaitingAsync(diner));
        diner.Site.Time.Now += TimeSpan.FromMinutes(1);
        Assert.Empty(await WaitingAsync(diner));
    }

    private static async Task<OrderDraft> OrderAsync(Diner diner, Table table)
    {
        var order = diner.Order(table, Diner.Line(diner.Karahi, diner.Full), Diner.Line(diner.Naan, diner.Plain));
        await diner.Till.SendAsync(new PlaceOrder(order));
        return order;
    }

    private static async Task<IEnumerable<(long, string)>> WaitingAsync(Diner diner) =>
        (await diner.Site.AskAsync(new ListUnservedTickets())).Select(t => (t.Number, t.DoneAt is null ? "making" : "finished"));
}
