using System.Data.Common;
using Engine.Contracts.Cash;
using Engine.Contracts.Customers;
using Engine.Contracts.Returns;
using Engine.Contracts.Sales;
using Engine.Contracts.Stock;
using Engine.Core.Amounts;
using Engine.Storage.Tests.Returns;
using Engine.Storage.Tests.Sales;

namespace Engine.Storage.Tests.Cash;

public sealed class CashTests(PostgresServer server)
{
    private static readonly DateOnly Today = new(2026, 12, 28);

    [Theory]
    [OnEachDatabase]
    public async Task Each_holder_of_cash_gets_a_result(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var (drawer, carrier) = (till.Site.Device, Guid.NewGuid());
        await till.SendAsync(new MoveCash(drawer, CashMoveKind.OpeningFloat, 5_000, null));
        await till.SendAsync(new CompleteSale(till.Example(Till.Pay(PaymentMethod.Cash, 2_204))));
        await till.SendAsync(new MoveCash(drawer, CashMoveKind.PaidOut, 500, "Gas"));
        await till.SendAsync(new MoveCash(carrier, CashMoveKind.PaidIn, 300, "Change for the way"));

        Assert.Equal("closing.count-missing", await till.RefusalAsync(new CloseDay(Today, [new(drawer, 6_704)])));
        Assert.Equal("closing.count-repeated", await till.RefusalAsync(new CloseDay(Today, [new(drawer, 1), new(drawer, 1)])));
        var closing = await till.SendAsync(new CloseDay(Today, [new(drawer, 6_700), new(carrier, 300)]));

        Assert.Equal([new(drawer, 6_704, 6_700, -4), new(carrier, 300, 300, 0)], closing.Holders);
        var saved = await till.ReadAsync(t => t.Closings.FindAsync(Today, CancellationToken.None));
        Assert.Equal(closing.Holders.OrderBy(h => h.Expected), saved!.Holders.OrderBy(h => h.Expected));
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_closed_day_accepts_nothing_more_and_a_later_return_is_on_the_next_day(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var sale = till.Example(Till.Pay(PaymentMethod.Cash, 2_204));
        await till.SendAsync(new CompleteSale(sale));
        await till.SendAsync(new CloseDay(Today, [new(till.Site.Device, 2_204)]));
        Assert.Equal("closing.day-closed", await till.RefusalAsync(new CloseDay(Today, [new(till.Site.Device, 2_204)])));

        // Still the same evening, but the day is over for the books.
        var refund = ReturnTests.Draft(sale, [new(sale.Lines[1].LineId, 4, true)], Till.Pay(PaymentMethod.Cash, 220.40m));
        await till.SendAsync(new ReturnGoods(refund));
        Assert.Equal(Today.AddDays(1), (await till.DocumentAsync(refund.ReturnId))!.BusinessDate);
        Assert.Equal(Today.AddDays(1), await till.SendAsync(new MoveCash(till.Site.Device, CashMoveKind.OpeningFloat, 1_000, null)));
        Assert.Equal(2_204, (await till.ReadAsync(t => t.Closings.FindAsync(Today, CancellationToken.None)))!.Holders[0].Expected);

        // The database refuses it as well, whoever asks.
        foreach (var table in new[] { "documents", "cash_entries", "stock_entries" })
        {
            var refusal = await Assert.ThrowsAnyAsync<DbException>(() => till.Site.Raw.CopyToAsync(table, Today, till.Site.Business));
            Assert.Contains("closed", refusal.Message, StringComparison.Ordinal);
        }
    }

    [Theory]
    [OnEachDatabase]
    public async Task Days_are_closed_in_order(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        await till.SendAsync(new CompleteSale(till.Example(Till.Pay(PaymentMethod.Cash, 2_204))));
        Assert.Equal("closing.day-not-started", await till.RefusalAsync(new CloseDay(Today.AddDays(1), [])));

        till.Site.Time.Now += TimeSpan.FromDays(1);
        await till.SendAsync(new CompleteSale(till.Example(Till.Pay(PaymentMethod.Card, 2_052))));
        Assert.Equal("closing.earlier-day-open", await till.RefusalAsync(new CloseDay(Today.AddDays(1), [])));

        await till.SendAsync(new CloseDay(Today, [new(till.Site.Device, 2_204)]));
        Assert.Empty((await till.SendAsync(new CloseDay(Today.AddDays(1), []))).Holders);
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_customer_pays_what_they_owe(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        await till.SendAsync(new CompleteSale(till.Example(Till.Pay(PaymentMethod.CustomerCredit, 2_204))));

        Assert.Equal(1_204, await till.SendAsync(new ReceiveCustomerPayment(till.Customer, Till.Pay(PaymentMethod.Cash, 1_000))));
        Assert.Equal(204, await till.SendAsync(new ReceiveCustomerPayment(till.Customer, Till.Pay(PaymentMethod.Raast, 1_000))));

        Assert.Equal("credit.amount-invalid", await till.RefusalAsync(new ReceiveCustomerPayment(till.Customer, Till.Pay(PaymentMethod.Cash, 0))));
        Assert.Equal("credit.method-invalid", await till.RefusalAsync(new ReceiveCustomerPayment(till.Customer, Till.Pay(PaymentMethod.CustomerCredit, 1))));
        Assert.Equal("credit.customer-missing", await till.RefusalAsync(new ReceiveCustomerPayment(Guid.NewGuid(), Till.Pay(PaymentMethod.Cash, 1))));
        Assert.Equal(1_000, (await till.SendAsync(new CloseDay(Today, [new(till.Site.Device, 1_000)]))).Holders[0].Expected);
    }

    [Theory]
    [OnEachDatabase]
    public async Task Stock_and_cash_changes_need_a_reason(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        Assert.Equal(20.5m, await till.SendAsync(new ChangeStock(till.Small.ItemId, null, null, 20.5m, "Delivery")));
        Assert.Equal(20m, await till.SendAsync(new ChangeStock(till.Small.ItemId, null, "batch", -0.5m, "Broken", "shelf")));

        Assert.Equal("stock.reason-missing", await till.RefusalAsync(new ChangeStock(till.Small.ItemId, null, null, 1, "")));
        Assert.Equal("stock.change-invalid", await till.RefusalAsync(new ChangeStock(till.Small.ItemId, null, null, 0, "Nothing")));
        Assert.Equal("stock.not-tracked", await till.RefusalAsync(new ChangeStock(Guid.NewGuid(), null, null, 1, "Delivery")));
        Assert.Equal("cash.reason-missing", await till.RefusalAsync(new MoveCash(till.Site.Device, CashMoveKind.PaidOut, 1, null)));
        Assert.Equal("cash.amount-invalid", await till.RefusalAsync(new MoveCash(till.Site.Device, CashMoveKind.PaidIn, -1, "Gift")));
        Assert.Equal("cash.kind-unknown", await till.RefusalAsync(new MoveCash(till.Site.Device, (CashMoveKind)9, 1, "Gift")));
        Assert.Equal(new Quantity(20), await till.StockAsync(till.Small));
    }
}
