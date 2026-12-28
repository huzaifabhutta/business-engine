using Engine.Contracts.Modules;
using Engine.Contracts.Orders;
using Engine.Storage.Tests.Orders;
using Engine.Storage.Tests.Sales;

namespace Engine.Storage.Tests.Modules;

public sealed class OrderCheckTests(PostgresServer server)
{
    [Theory]
    [OnEachDatabase]
    public async Task A_module_can_refuse_a_new_or_changed_order_and_sees_what_it_was_before(DatabaseKind kind)
    {
        await using var site = await TestSite.CreateAsync(kind, server);
        await site.InstallAsync(new FakeModule("fake", r => r.AddOrderCheck(new AtMostOneNewLine())));
        var till = await Till.OpenAsync(site, "fake");
        var order = OrderTests.Draft(till);
        var two = order with { Lines = [.. order.Lines, Till.Line(till.Small, 1)] };
        var four = two with { Lines = [.. two.Lines, Till.Line(till.Small, 1), Till.Line(till.Small, 1)] };

        Assert.Equal("order.refused-by-module", await till.RefusalAsync(new PlaceOrder(two)));
        await till.SendAsync(new PlaceOrder(order));
        Assert.Equal("order.refused-by-module", await till.RefusalAsync(new ChangeOrder(four, 1)));
        Assert.Equal(1, Assert.Single(await site.AskAsync(new ListOpenOrders())).Version);
        Assert.Equal(2, await till.SendAsync(new ChangeOrder(two, 1)));

        await site.SwitchAsync();
        Assert.Equal(3, await till.SendAsync(new ChangeOrder(four, 2)));
    }

    private sealed class AtMostOneNewLine : IOrderCheck
    {
        public ValueTask<string?> CheckAsync(OrderDraft order, OrderDraft? before, ModuleContext context, CancellationToken cancel) =>
            new(order.Lines.Count - (before?.Lines.Count ?? 0) > 1 ? "Please add one by one." : null);
    }
}
