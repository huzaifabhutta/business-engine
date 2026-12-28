using Engine.Contracts.Cash;
using Engine.Contracts.Commands;
using Engine.Contracts.Returns;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Storage.Tests.Returns;

namespace Engine.Storage.Tests.Sales;

public sealed class ListSalesTests(PostgresServer server)
{
    private static readonly DateOnly Today = new(2026, 12, 28);

    [Theory]
    [OnEachDatabase]
    public async Task The_bills_of_a_day_show_how_they_were_paid_and_what_came_back(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        Assert.Empty(await till.Site.AskAsync(new ListSales(null)));
        var sale = till.Example(Till.Pay(PaymentMethod.Card, 1_000), Till.Pay(PaymentMethod.Cash, 1_204));
        await till.SendAsync(new CompleteSale(sale));
        till.Site.Time.Now += TimeSpan.FromMinutes(5);
        await till.SendAsync(new ReturnGoods(ReturnTests.Draft(sale, [new(sale.Lines[1].LineId, 1, true)], Till.Pay(PaymentMethod.Cash, 55.10m))));

        var bills = await till.Site.AskAsync(new ListSales(null));
        var (note, sold) = (bills[0], bills[1]);
        Assert.Equal((DocumentKind.CreditNote, sale.SaleId, 55.10m), (note.Kind, note.OriginalDocumentId, note.Total));
        Assert.Equal(("Small", 1m, 0m, 55.10m), note.Lines.Select(l => (l.Name, l.Quantity, l.Returned, l.Total)).Single());
        Assert.Equal((DocumentKind.Sale, sale.SaleId, "LHR-1-000001", till.Site.User, 2_204m), (sold.Kind, sold.DocumentId, sold.InvoiceNumber, sold.OperatorId, sold.Total));
        Assert.Equal([("Large", 1m, 0m, 1_983.60m), ("Small", 4m, 1m, 220.40m)], sold.Lines.Select(l => (l.Name, l.Quantity, l.Returned, l.Total)));
        Assert.Equal(sale.Payments, sold.Payments);
        Assert.Equal(sale.Lines[1].LineId, sold.Lines[1].LineId);
    }

    [Theory]
    [OnEachDatabase]
    public async Task Only_a_manager_looks_at_the_bills_of_earlier_days(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        await till.SendAsync(new CompleteSale(till.Example(Till.Pay(PaymentMethod.Cash, 2_204))));
        await till.SendAsync(new CloseDay(Today, [new(till.Site.Device, 2_204)]));

        till.Site.Role = StaffRole.Operator;
        Assert.Empty(await till.Site.AskAsync(new ListSales(null)));
        Assert.Equal("permission.missing", (await Assert.ThrowsAsync<CommandRefusedException>(() => till.Site.AskAsync(new ListSales(Today)))).Code);
        till.Site.Role = StaffRole.Manager;
        Assert.Single(await till.Site.AskAsync(new ListSales(Today)));
        Assert.Empty(await till.Site.AskAsync(new ListSales(Today.AddDays(-1))));
    }

    [Theory]
    [OnEachDatabase]
    public async Task What_a_return_would_pay_back_is_exactly_what_is_paid_back(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var sale = till.Example(Till.Pay(PaymentMethod.Cash, 98.77m)) with { Lines = [Till.Line(till.Small, 3)], BillDiscount = 64.85m };
        await till.SendAsync(new CompleteSale(sale));

        // 85.15 and 13.62 tax cannot be divided by 3, so the parts differ.
        var paid = new List<decimal>();
        for (var i = 0; i < 3; i++)
        {
            ReturnLine[] lines = [new(sale.Lines[0].LineId, 1, true)];
            var price = await till.Site.AskAsync(new PriceReturn(sale.SaleId, lines));
            var note = await till.SendAsync(new ReturnGoods(ReturnTests.Draft(sale, lines, Till.Pay(PaymentMethod.Cash, price.Total))));
            Assert.Equal((price.Net, price.Tax, price.Total), (note.Net, note.Tax, note.Total));
            paid.Add(note.Total);
        }

        Assert.Equal((98.77m, 2), (paid.Sum(), paid.Distinct().Count()));
        Assert.Equal("return.too-much", await RefusalAsync(sale.SaleId, sale.Lines[0].LineId));
        Assert.Equal("return.line-unknown", await RefusalAsync(sale.SaleId, Guid.NewGuid()));
        Assert.Equal("return.sale-unknown", await RefusalAsync(Guid.NewGuid(), Guid.NewGuid()));

        async Task<string> RefusalAsync(Guid saleId, Guid lineId) => (await Assert.ThrowsAsync<CommandRefusedException>(
            () => till.Site.AskAsync(new PriceReturn(saleId, [new(lineId, 1, true)])))).Code;
    }
}
