using Engine.Contracts.Orders;
using Engine.Contracts.Sales;
using Engine.Core.Closing;
using Engine.Runtime.Orders;
using Engine.Storage.Tests.Sales;

namespace Engine.Storage.Tests.Orders;

public sealed class JoinOrdersTests(PostgresServer server)
{
    [Theory]
    [OnEachDatabase]
    public async Task Joining_moves_every_line_and_advance_into_one_order_that_is_paid_once(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var (stays, ends) = await PlaceTwoAsync(till);

        Assert.Equal(2, await till.SendAsync(new JoinOrders(stays.OrderId, 1, ends.OrderId, 1)));

        var open = Assert.Single(await till.Site.AskAsync(new ListOpenOrders()));
        Assert.Equal((stays.OrderId, "7"), (open.Content.OrderId, open.Content.Attributes!["spot"]));
        Assert.Equal([.. stays.Lines, .. ends.Lines], open.Content.Lines);
        Assert.Equal([.. stays.Advances, .. ends.Advances], open.Content.Advances);
        var ended = await FindAsync(till, ends.OrderId);
        Assert.Equal((FulfilmentStatus.Cancelled, stays.OrderId, 2), (ended.Status, ended.JoinedInto, ended.Version));

        // Otherwise the same money would be owed to the guests twice.
        Assert.Empty(ended.Content.Advances);

        // 1,850 and 16% tax are 2,146, and 500 of it was paid before.
        await till.SendAsync(new CompleteSale(OrderTests.Sale(open.Content, [.. open.Content.Advances, Till.Pay(PaymentMethod.Cash, 1_646)])));
        var cash = await till.ReadAsync(t => t.Cash.ReadAsync(new DateOnly(2026, 12, 28), CancellationToken.None));
        Assert.Equal(
            [(CashMovementKind.PaidIn, 200m), (CashMovementKind.PaidIn, 300m), (CashMovementKind.Sale, 1_646m)],
            cash.Select(c => (c.Kind, c.Amount.Amount)).OrderBy(c => c.Amount));
    }

    [Theory]
    [OnEachDatabase]
    public async Task An_order_that_someone_changed_meanwhile_is_not_joined_and_both_stay_as_they_were(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var (stays, ends) = await PlaceTwoAsync(till);
        var changed = ends with { Lines = [.. ends.Lines, Till.Line(till.Large, 3)] };
        await till.SendAsync(new ChangeOrder(changed, 1));

        Assert.Equal("order.changed-meanwhile", await till.RefusalAsync(new JoinOrders(stays.OrderId, 1, ends.OrderId, 1)));
        Assert.Equal("order.changed-meanwhile", await till.RefusalAsync(new JoinOrders(stays.OrderId, 2, ends.OrderId, 2)));

        Assert.Equal(stays.Lines, (await FindAsync(till, stays.OrderId)).Content.Lines);
        Assert.Equal(changed.Lines, (await FindAsync(till, ends.OrderId)).Content.Lines);
    }

    [Theory]
    [OnEachDatabase]
    public async Task Only_two_different_open_orders_can_be_joined(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var (stays, ends) = await PlaceTwoAsync(till);

        Assert.Equal("order.same", await till.RefusalAsync(new JoinOrders(stays.OrderId, 1, stays.OrderId, 1)));
        Assert.Equal("order.unknown", await till.RefusalAsync(new JoinOrders(stays.OrderId, 1, Guid.NewGuid(), 1)));
        await till.SendAsync(new JoinOrders(stays.OrderId, 1, ends.OrderId, 1));
        Assert.Equal("order.finished", await till.RefusalAsync(new JoinOrders(stays.OrderId, 2, ends.OrderId, 2)));
        Assert.Equal("order.finished", await till.RefusalAsync(new ChangeOrder(ends, 2)));
    }

    private static async Task<(OrderDraft Stays, OrderDraft Ends)> PlaceTwoAsync(Till till)
    {
        var stays = OrderTests.Draft(till) with
        {
            Attributes = new Dictionary<string, string> { ["spot"] = "7" },
            Advances = [Till.Pay(PaymentMethod.Cash, 200)],
        };
        var ends = OrderTests.Draft(till) with { Lines = [Till.Line(till.Small, 1)], Advances = [Till.Pay(PaymentMethod.Cash, 300)] };
        await till.SendAsync(new PlaceOrder(stays));
        await till.SendAsync(new PlaceOrder(ends));
        return (stays, ends);
    }

    private static async Task<Order> FindAsync(Till till, Guid id) => (await till.ReadAsync(t => t.Orders.FindAsync(id, CancellationToken.None)))!;
}
