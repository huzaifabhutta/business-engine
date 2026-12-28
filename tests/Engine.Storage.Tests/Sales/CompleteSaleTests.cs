using Engine.Contracts.Sales;
using Engine.Core.Amounts;
using Engine.Core.Closing;
using Engine.Runtime.Sales;

namespace Engine.Storage.Tests.Sales;

public sealed class CompleteSaleTests(PostgresServer server)
{
    [Theory]
    [OnEachDatabase]
    public async Task A_sale_saves_document_cash_and_stock_together(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var draft = till.Example(Till.Pay(PaymentMethod.Cash, 2_204));

        var sale = await till.SendAsync(new CompleteSale(draft));

        Assert.Equal(new CompletedSale(draft.SaleId, "LHR-1-000001", 1_900, 304, 2_204), sale);
        var document = await till.DocumentAsync(draft.SaleId);
        Assert.Equal(("Ayesha", "Sample Business", new DateOnly(2026, 12, 28)), (document!.Header.OperatorName, document.Header.BusinessName, document.BusinessDate));
        Assert.Equal((new Quantity(-1), new Quantity(-4)), (await till.StockAsync(till.Large), await till.StockAsync(till.Small)));

        var cash = Assert.Single(await till.ReadAsync(t => t.Cash.ReadAsync(document.BusinessDate, CancellationToken.None)));
        Assert.Equal((till.Site.Device, CashMovementKind.Sale, new Money(2_204), draft.SaleId), (cash.HolderId, cash.Kind, cash.Amount, cash.DocumentId));
        Assert.Contains("sale.completed", (await till.ReadAsync(t => t.Audit.ReadAsync(0, 100, CancellationToken.None))).Select(e => e.Action));
    }

    [Theory]
    [OnEachDatabase]
    public async Task The_tax_rate_follows_the_way_of_paying(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        Assert.Equal(152, (await till.SendAsync(new CompleteSale(till.Example(Till.Pay(PaymentMethod.Card, 2_052))))).Tax);

        // Partly cash means the cash rate for the whole bill.
        var mixed = await till.SendAsync(new CompleteSale(till.Example(Till.Pay(PaymentMethod.Raast, 2_000), Till.Pay(PaymentMethod.Cash, 204))));
        Assert.Equal((304, "LHR-1-000002"), (mixed.Tax, mixed.InvoiceNumber));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Payments_that_differ_from_the_total_are_refused_and_nothing_is_saved(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        foreach (var amount in new[] { 2_203.99m, 2_204.01m, 0m, -2_204m })
            Assert.StartsWith("document.", await till.RefusalAsync(new CompleteSale(till.Example(Till.Pay(PaymentMethod.Cash, amount)))), StringComparison.Ordinal);
        Assert.Equal("document.not-paid", await till.RefusalAsync(new CompleteSale(till.Example())));

        Assert.Equal(0, await till.Site.Raw.ReadAsync<int>("SELECT (SELECT COUNT(*) FROM documents) + (SELECT COUNT(*) FROM cash_entries) + (SELECT COUNT(*) FROM stock_entries)"));
        Assert.Equal("LHR-1-000001", (await till.SendAsync(new CompleteSale(till.Example(Till.Pay(PaymentMethod.Cash, 2_204))))).InvoiceNumber);
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_sale_on_credit_raises_what_the_customer_owes(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var credit = Till.Pay(PaymentMethod.CustomerCredit, 2_204);

        Assert.Equal("credit.customer-missing", await till.RefusalAsync(new CompleteSale(till.Example(credit) with { ContactId = null })));
        Assert.Equal("credit.customer-missing", await till.RefusalAsync(new CompleteSale(till.Example(credit) with { ContactId = Guid.NewGuid() })));
        await till.SendAsync(new CompleteSale(till.Example(credit)));

        Assert.Equal(new Money(2_204), await till.BalanceAsync());
        Assert.Empty(await till.ReadAsync(t => t.Cash.ReadAsync(new DateOnly(2026, 12, 28), CancellationToken.None)));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Wrong_sales_are_refused(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var good = till.Example(Till.Pay(PaymentMethod.Cash, 2_204));
        await till.SendAsync(new CompleteSale(good));

        Assert.Equal("sale.exists", await till.RefusalAsync(new CompleteSale(good)));
        var next = good with { SaleId = Guid.NewGuid() };
        Assert.Equal("bill.empty", await till.RefusalAsync(new CompleteSale(next with { Lines = [] })));
        Assert.Equal("sale.line-repeated", await till.RefusalAsync(new CompleteSale(next with { Lines = [next.Lines[0], next.Lines[0]] })));
        Assert.Equal("sale.item-unknown", await till.RefusalAsync(new CompleteSale(next with { Lines = [next.Lines[0] with { ItemId = Guid.NewGuid() }] })));
        Assert.Equal("sale.tax-category-wrong", await till.RefusalAsync(new CompleteSale(next with { Lines = [next.Lines[0] with { TaxCategory = "none" }] })));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Unknown_devices_and_people_cannot_sell(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var sale = new CompleteSale(till.Example(Till.Pay(PaymentMethod.Cash, 2_204)));
        var context = till.Site.Context();

        foreach (var (code, wrong) in new[]
        {
            ("device.not-approved", context with { DeviceId = Guid.NewGuid() }), ("staff.unknown", context with { UserId = Guid.NewGuid() }),
            ("settings.missing", context with { SiteId = Guid.NewGuid() }),
        })
        {
            var refusal = await Assert.ThrowsAsync<Contracts.Commands.CommandRefusedException>(() => till.Site.Engine.ExecuteAsync(sale, wrong, CancellationToken.None));
            Assert.Equal(code, refusal.Code);
        }
    }

    [Fact]
    public void Only_cards_wallets_and_qr_payments_get_the_digital_rate() => Assert.Equal(
        [PaymentMethod.Card, PaymentMethod.Raast, PaymentMethod.Wallet],
        Enum.GetValues<PaymentMethod>().Where(m => PaymentRules.KindOf(m) == Core.Taxes.PaymentKind.Digital));
}
