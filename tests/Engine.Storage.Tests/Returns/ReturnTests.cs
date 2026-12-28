using Engine.Contracts.Returns;
using Engine.Contracts.Sales;
using Engine.Core.Amounts;
using Engine.Core.Closing;
using Engine.Storage.Tests.Sales;

namespace Engine.Storage.Tests.Returns;

public sealed class ReturnTests(PostgresServer server)
{
    [Theory]
    [OnEachDatabase]
    public async Task A_return_gives_back_money_and_stock_and_points_to_the_sale(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var sale = await SellAsync(till, PaymentMethod.Cash);

        // The small ones cost 200 of 2,000, so they carry 10 of the discount of 100, and 16% tax on 190.
        var note = await till.SendAsync(new ReturnGoods(Draft(sale, [new(sale.Lines[1].LineId, 4, true)], Till.Pay(PaymentMethod.Cash, 220.40m))));

        Assert.Equal(("LHR-1-000002", 190m, 30.40m, 220.40m), (note.InvoiceNumber, note.Net, note.Tax, note.Total));
        var document = (await till.DocumentAsync(note.SaleId))!;
        Assert.Equal((DocumentKind.CreditNote, sale.SaleId), (document.Kind, document.OriginalDocumentId));
        Assert.Equal(sale.Lines[1].LineId, document.Lines[0].OriginalLineId);
        Assert.Equal(new Quantity(0), await till.StockAsync(till.Small));
        var cash = await till.ReadAsync(t => t.Cash.ReadAsync(document.BusinessDate, CancellationToken.None));
        Assert.Contains(cash, c => c.Kind == CashMovementKind.Refund && c.Amount == new Money(220.40m));
        Assert.Contains("sale.returned", (await till.Site.EventsAsync()).Select(e => e.Type));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Parts_returned_one_by_one_give_back_exactly_the_total(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var sale = till.Example(Till.Pay(PaymentMethod.CustomerCredit, 126.06m)) with { Lines = [Till.Line(till.Small, 3)], BillDiscount = 41.33m };
        await till.SendAsync(new CompleteSale(sale));
        Assert.Equal(new Money(126.06m), await till.BalanceAsync());

        foreach (var total in new[] { 42.02m, 42.02m, 42.02m })
            await till.SendAsync(new ReturnGoods(Draft(sale, [new(sale.Lines[0].LineId, 1, false)], Till.Pay(PaymentMethod.CustomerCredit, total))));

        Assert.Equal(new Money(0), await till.BalanceAsync());
        Assert.Equal("return.too-much", await till.RefusalAsync(new ReturnGoods(Draft(sale, [new(sale.Lines[0].LineId, 0.001m, false)]))));
        Assert.Equal(new Quantity(-3), await till.StockAsync(till.Small));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Wrong_returns_are_refused_and_change_nothing(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var sale = await SellAsync(till, PaymentMethod.Cash);
        var line = new ReturnLine(sale.Lines[1].LineId, 4, true);
        var good = Draft(sale, [line], Till.Pay(PaymentMethod.Cash, 220.40m));

        Assert.Equal("return.reason-missing", await till.RefusalAsync(new ReturnGoods(good with { Reason = " " })));
        Assert.Equal("return.line-repeated", await till.RefusalAsync(new ReturnGoods(good with { Lines = [line, line] })));
        Assert.Equal("return.sale-unknown", await till.RefusalAsync(new ReturnGoods(good with { SaleId = Guid.NewGuid() })));
        Assert.Equal("return.line-unknown", await till.RefusalAsync(new ReturnGoods(good with { Lines = [line with { SaleLineId = Guid.NewGuid() }] })));
        Assert.Equal("return.too-much", await till.RefusalAsync(new ReturnGoods(good with { Lines = [line with { Quantity = 5 }] })));
        Assert.Equal("document.not-paid", await till.RefusalAsync(new ReturnGoods(good with { Refunds = [Till.Pay(PaymentMethod.Cash, 220.41m)] })));
        Assert.Equal("document.empty", await till.RefusalAsync(new ReturnGoods(good with { Lines = [] })));
        Assert.Equal(1, await till.Site.Raw.ReadAsync<int>("SELECT COUNT(*) FROM documents"));

        await till.SendAsync(new ReturnGoods(good));
        Assert.Equal("return.exists", await till.RefusalAsync(new ReturnGoods(good)));
        Assert.Equal("return.sale-unknown", await till.RefusalAsync(new ReturnGoods(good with { ReturnId = Guid.NewGuid(), SaleId = good.ReturnId })));
    }

    internal static ReturnDraft Draft(SaleDraft sale, ReturnLine[] lines, params Payment[] refunds) => new(Guid.NewGuid(), sale.SaleId, lines, refunds, "Not wanted");

    private static async Task<SaleDraft> SellAsync(Till till, PaymentMethod method)
    {
        var sale = till.Example(Till.Pay(method, 2_204));
        await till.SendAsync(new CompleteSale(sale));
        return sale;
    }
}
