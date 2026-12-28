using Engine.Contracts.Modules;
using Engine.Contracts.Orders;
using Engine.Contracts.Reports;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Storage.Tests.Orders;
using Engine.Storage.Tests.Sales;

namespace Engine.Storage.Tests.Modules;

public sealed class StartedWorkTests(PostgresServer server)
{
    [Theory]
    [OnEachDatabase]
    public async Task Started_work_is_only_taken_off_with_permission_and_a_reason_that_the_owner_sees(DatabaseKind kind)
    {
        var work = new Work();
        var till = await OpenAsync(kind, work);
        await using var site = till.Site;
        var line = Till.Line(till.Large, 3);
        var order = OrderTests.Draft(till) with { Lines = [line, Till.Line(till.Small, 1)] };
        await till.SendAsync(new PlaceOrder(order));
        work.Started[line.LineId] = 2;

        // One of the three was not started yet, and more can always be added.
        site.Role = StaffRole.Operator;
        Assert.Equal(2, await till.SendAsync(Change(order, line with { Quantity = 2 }, 1)));
        Assert.Equal(3, await till.SendAsync(Change(order, line with { Quantity = 5 }, 2)));

        Loss[] losses =
        [
            new("fewer", [line with { Quantity = 1 }]),
            new("none", []),
            new("another item under the same ID", [line with { ItemId = till.Small.ItemId, UnitPrice = 50 }]),
            new("another price", [line with { Quantity = 5, UnitPrice = 1_700 }]),
            new("the same again as a new line", [Till.Line(till.Large, 5)]),
        ];
        foreach (var loss in losses)
            Assert.Equal((loss.What, "permission.missing"), (loss.What, await till.RefusalAsync(Change(order, 3, "Guest left", loss.Lines))));

        site.Role = StaffRole.Manager;
        foreach (var reason in new[] { null, "", "  " })
            Assert.Equal("order.reason-missing", await till.RefusalAsync(Change(order, 3, reason, line with { Quantity = 1 })));
        Assert.Empty(await ExceptionsAsync(till));
        await till.SendAsync(Change(order, 3, "Guest left", line with { Quantity = 1.5m }));

        // Half of a started one, at 1,800.
        Assert.Equal((ExceptionKind.Cancellation, 900m, "Guest left"), (await ExceptionsAsync(till)).Select(e => (e.Kind, e.Amount, e.Reason!)).Single());
    }

    [Theory]
    [OnEachDatabase]
    public async Task An_order_with_started_work_is_only_cancelled_with_permission(DatabaseKind kind)
    {
        var work = new Work();
        var till = await OpenAsync(kind, work);
        await using var site = till.Site;
        var (started, fresh) = (OrderTests.Draft(till), OrderTests.Draft(till));
        await till.SendAsync(new PlaceOrder(started));
        await till.SendAsync(new PlaceOrder(fresh));
        work.Started[started.Lines[0].LineId] = 1;

        site.Role = StaffRole.Operator;
        await till.SendAsync(new ChangeFulfilment(fresh.OrderId, FulfilmentStatus.Cancelled, null, "Wrong table"));
        var cancel = new ChangeFulfilment(started.OrderId, FulfilmentStatus.Cancelled, null, "Guests left");
        Assert.Equal("permission.missing", await till.RefusalAsync(cancel));
        site.Role = StaffRole.Manager;
        Assert.Equal(FulfilmentStatus.Cancelled, await till.SendAsync(cancel));
        Assert.Equal(2, (await ExceptionsAsync(till)).Count);
    }

    private async Task<Till> OpenAsync(DatabaseKind kind, Work work)
    {
        var site = await TestSite.CreateAsync(kind, server);
        await site.InstallAsync(new FakeModule("fake", r => r.AddStartedWork(work)));
        return await Till.OpenAsync(site, "fake");
    }

    private static ChangeOrder Change(OrderDraft order, SaleLine line, int basedOn) => Change(order, basedOn, null, line);

    private static ChangeOrder Change(OrderDraft order, int basedOn, string? reason, params SaleLine[] lines) =>
        new(order with { Lines = [.. lines, order.Lines[1]] }, basedOn) { Reason = reason };

    private static Task<IReadOnlyList<ExceptionRecord>> ExceptionsAsync(Till till) => till.ReadAsync(
        t => t.Reports.ReadExceptionsAsync(new ReportRequest(till.Site.Business, [till.Site.Site], new DateOnly(2026, 1, 1), new DateOnly(2027, 12, 31)), CancellationToken.None));

    private sealed record Loss(string What, SaleLine[] Lines);

    private sealed class Work : IStartedWork
    {
        public Dictionary<Guid, decimal> Started { get; } = [];

        public ValueTask<IReadOnlyDictionary<Guid, decimal>> FindAsync(Guid orderId, ModuleContext context, CancellationToken cancel) => new(Started);
    }
}
