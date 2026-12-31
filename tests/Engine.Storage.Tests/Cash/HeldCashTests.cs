using Engine.Contracts.Cash;
using Engine.Contracts.Sales;
using Engine.Storage.Tests.Orders;
using Engine.Storage.Tests.Sales;

namespace Engine.Storage.Tests.Cash;

/// <summary>Cash between a person and a drawer.</summary>
public sealed class HeldCashTests(PostgresServer server)
{
    private static readonly DateOnly Today = new(2026, 12, 28);

    [Theory]
    [OnEachDatabase]
    public async Task Cash_belongs_to_its_holder_until_a_counter_has_received_it(DatabaseKind kind)
    {
        await using var floor = await Floor.OpenAsync(kind, server);
        var till = floor.Till;
        Assert.Equal("cash.none-held", await till.RefusalAsync(new OfferCash()));
        var first = await floor.CollectAsync();
        till.Site.Time.Now += TimeSpan.FromMinutes(5);
        var second = await floor.CollectAsync();
        var own = await till.Site.AskAsync(new ReadOwnCash());
        Assert.Equal((4_176m, null), (own.Amount, own.OfferedAt));
        Assert.Equal([second.SaleId, first.SaleId], own.Payments.Select(p => p.SaleId));

        Assert.Equal(4_176, await till.SendAsync(new OfferCash()));
        floor.GoToCounter();
        Assert.Equal([new HeldAmount(floor.Bilal, "Bilal", 4_176, till.Site.Time.Now)], (await till.Site.AskAsync(new ReadOpenDay())).Held);
        Assert.Equal(0, await till.SendAsync(new ReceiveCash(floor.Bilal, 4_176, 4_176)));
        Assert.Equal((0m, 4_176m), (await floor.ExpectedAsync(floor.Bilal, Today), await floor.ExpectedAsync(floor.Counter, Today)));

        // Whoever gave everything away has nothing to count.
        var day = await till.Site.AskAsync(new ReadOpenDay());
        Assert.Empty(day.Held);
        Assert.Equal(floor.Counter, Assert.Single(day.Holders).HolderId);
        var closing = await till.SendAsync(new CloseDay(Today, [new(floor.Counter, 4_176)]));
        Assert.Equal([new(floor.Counter, 4_176, 4_176, 0)], closing.Holders);
        var saved = await till.ReadAsync(t => t.Closings.FindAsync(Today, CancellationToken.None));
        Assert.Contains(new HolderClosing(floor.Bilal, 0, 0, 0), saved!.Holders);

        floor.GoToPhone();
        own = await till.Site.AskAsync(new ReadOwnCash());
        Assert.Equal((0m, null, 0), (own.Amount, own.OfferedAt, own.Payments.Count));
    }

    [Theory]
    [OnEachDatabase]
    public async Task What_is_missing_stays_under_the_name_of_the_holder(DatabaseKind kind)
    {
        await using var floor = await Floor.OpenAsync(kind, server);
        var till = floor.Till;
        await floor.CollectAsync();
        floor.GoToCounter();
        Assert.Equal("cash.more-than-held", await till.RefusalAsync(new ReceiveCash(floor.Bilal, 2_088, 2_100)));
        Assert.Equal("cash.amount-invalid", await till.RefusalAsync(new ReceiveCash(floor.Bilal, 2_088, 0)));
        Assert.Equal("cash.held-changed", await till.RefusalAsync(new ReceiveCash(floor.Counter, 0, 1)));
        Assert.Equal(88, await till.SendAsync(new ReceiveCash(floor.Bilal, 2_088, 2_000)));

        floor.GoToPhone();
        await floor.CollectAsync();
        var own = await till.Site.AskAsync(new ReadOwnCash());
        Assert.Equal((2_176m, 1), (own.Amount, own.Payments.Count));

        floor.GoToCounter();
        Assert.Equal("closing.count-missing", await till.RefusalAsync(new CloseDay(Today, [new(floor.Counter, 2_000)])));
        var closing = await till.SendAsync(new CloseDay(Today, [new(floor.Counter, 2_000), new(floor.Bilal, 2_088)]));
        Assert.Equal([new(floor.Bilal, 2_176, 2_088, -88), new(floor.Counter, 2_000, 2_000, 0)], closing.Holders.OrderByDescending(h => h.Expected));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Cash_that_is_received_after_midnight_belongs_to_the_day_when_it_was_taken(DatabaseKind kind)
    {
        await using var floor = await Floor.OpenAsync(kind, server);
        var till = floor.Till;
        await floor.CollectAsync();
        till.Site.Time.Now += TimeSpan.FromDays(1);
        await floor.CollectAsync();

        floor.GoToCounter();
        Assert.Equal(176, await till.SendAsync(new ReceiveCash(floor.Bilal, 4_176, 4_000)));
        Assert.Equal((0m, 2_088m), (await floor.ExpectedAsync(floor.Bilal, Today), await floor.ExpectedAsync(floor.Counter, Today)));
        Assert.Equal((176m, 1_912m), (await floor.ExpectedAsync(floor.Bilal, Today.AddDays(1)), await floor.ExpectedAsync(floor.Counter, Today.AddDays(1))));
        await till.SendAsync(new CloseDay(Today, [new(floor.Counter, 2_088)]));
        Assert.Equal(176, Assert.Single((await till.Site.AskAsync(new ReadOpenDay())).Held).Amount);
    }

    [Theory]
    [OnEachDatabase]
    public async Task Two_who_receive_the_same_cash_count_it_once(DatabaseKind kind)
    {
        await using var floor = await Floor.OpenAsync(kind, server);
        await floor.CollectAsync();
        floor.GoToCounter();
        var results = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => TryAsync(floor.Till, new ReceiveCash(floor.Bilal, 2_088, 2_088))));
        Assert.Equal(["cash.held-changed", "cash.held-changed", "cash.held-changed", "done"], results.Order(StringComparer.Ordinal));
        Assert.Equal((0m, 2_088m), (await floor.ExpectedAsync(floor.Bilal, Today), await floor.ExpectedAsync(floor.Counter, Today)));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Two_who_take_the_payment_of_the_same_order_count_it_once(DatabaseKind kind)
    {
        await using var floor = await Floor.OpenAsync(kind, server);
        var order = await floor.OrderAsync();
        var results = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => TryAsync(floor.Till, new CompleteSale(OrderTests.Sale(order, Till.Pay(PaymentMethod.Cash, 2_088))))));
        Assert.Single(results, "done");
        Assert.Equal(2_088, await floor.ExpectedAsync(floor.Bilal, Today));
    }

    private static async Task<string> TryAsync<TResult>(Till till, Engine.Contracts.Commands.ICommand<TResult> command)
    {
        try
        {
            await till.SendAsync(command);
            return "done";
        }
        catch (Engine.Contracts.Commands.CommandRefusedException refusal)
        {
            return refusal.Code;
        }
    }
}
