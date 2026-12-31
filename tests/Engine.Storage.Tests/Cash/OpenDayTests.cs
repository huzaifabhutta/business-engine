using Engine.Contracts.Cash;
using Engine.Contracts.Orders;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Storage.Tests.Orders;
using Engine.Storage.Tests.Sales;

namespace Engine.Storage.Tests.Cash;

public sealed class OpenDayTests(PostgresServer server)
{
    private static readonly DateOnly Today = new(2026, 12, 28);

    [Theory]
    [OnEachDatabase]
    public async Task Everyone_with_cash_is_asked_to_count_by_name_and_without_an_amount(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var empty = await till.Site.AskAsync(new ReadOpenDay());
        Assert.Equal((Today, 0, 0), (empty.BusinessDate, empty.Holders.Count, empty.OpenOrders));

        await till.SendAsync(new MoveCash(till.Site.Device, CashMoveKind.OpeningFloat, 5_000, null));
        await till.SendAsync(new MoveCash(till.Site.Staff[StaffRole.Operator], CashMoveKind.PaidIn, 700, "Change for the way"));
        await till.SendAsync(new PlaceOrder(OrderTests.Draft(till)));
        till.Site.Role = StaffRole.Operator;
        var day = await till.Site.AskAsync(new ReadOpenDay());
        Assert.Equal([new(till.Site.Device, "Counter", true), new(till.Site.Staff[StaffRole.Operator], "Sana", false)], day.Holders);
        Assert.Equal(1, day.OpenOrders);

        // Counting exactly these is enough to close the day.
        await till.SendAsync(new CloseDay(day.BusinessDate, [.. day.Holders.Select(h => new CashCount(h.HolderId, 1))]));
        Assert.Equal(Today.AddDays(1), (await till.Site.AskAsync(new ReadOpenDay())).BusinessDate);
    }

    [Theory]
    [OnEachDatabase]
    public async Task Cash_that_was_moved_is_listed_and_what_sales_brought_in_is_not(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        await till.SendAsync(new MoveCash(till.Site.Device, CashMoveKind.OpeningFloat, 5_000, null));
        till.Site.Time.Now += TimeSpan.FromMinutes(5);
        await till.SendAsync(new CompleteSale(till.Example(Till.Pay(PaymentMethod.Cash, 2_204))));
        till.Site.Time.Now += TimeSpan.FromMinutes(5);
        await till.SendAsync(new MoveCash(till.Site.Device, CashMoveKind.PaidOut, 350.50m, "Gas"));
        Assert.Equal(
            [
                new(till.Site.Device, CashMoveKind.PaidOut, 350.50m, "Gas", till.Site.Time.Now, till.Site.User),
                new(till.Site.Device, CashMoveKind.OpeningFloat, 5_000, null, till.Site.Time.Now.AddMinutes(-10), till.Site.User),
            ],
            (await till.Site.AskAsync(new ReadOpenDay())).Moves);
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_day_that_nobody_closed_comes_first(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        await till.SendAsync(new CompleteSale(till.Example(Till.Pay(PaymentMethod.Cash, 2_204))));
        till.Site.Time.Now += TimeSpan.FromDays(1);
        await till.SendAsync(new CompleteSale(till.Example(Till.Pay(PaymentMethod.Cash, 2_204))));
        var day = await till.Site.AskAsync(new ReadOpenDay());
        Assert.Equal((Today, true, true), (day.BusinessDate, day.CanClose, day.IsEarlier));
    }

    [Theory]
    [OnEachDatabase]
    public async Task After_an_early_closing_the_next_day_cannot_be_closed_before_it_has_started(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        await till.SendAsync(new CompleteSale(till.Example(Till.Pay(PaymentMethod.Cash, 2_204))));
        Assert.True((await till.Site.AskAsync(new ReadOpenDay())).CanClose);
        await till.SendAsync(new CloseDay(Today, [new(till.Site.Device, 2_204)]));

        // The cash for the morning can be put into the drawer already.
        await till.SendAsync(new MoveCash(till.Site.Device, CashMoveKind.OpeningFloat, 1_000, null));
        var next = await till.Site.AskAsync(new ReadOpenDay());
        Assert.Equal((Today.AddDays(1), false, false), (next.BusinessDate, next.CanClose, next.IsEarlier));
        Assert.Equal("closing.day-not-started", await till.RefusalAsync(new CloseDay(next.BusinessDate, [new(till.Site.Device, 1_000)])));

        till.Site.Time.Now += TimeSpan.FromDays(1);
        Assert.True((await till.Site.AskAsync(new ReadOpenDay())).CanClose);
        await till.SendAsync(new CloseDay(next.BusinessDate, [new(till.Site.Device, 1_000)]));
    }
}
