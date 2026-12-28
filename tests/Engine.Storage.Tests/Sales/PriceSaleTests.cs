using Engine.Contracts.Sales;
using Engine.Contracts.Security;

namespace Engine.Storage.Tests.Sales;

public sealed class PriceSaleTests(PostgresServer server)
{
    [Theory]
    [OnEachDatabase]
    public async Task The_price_for_each_way_of_paying_is_exactly_what_is_charged_later(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        till.Site.Role = StaffRole.Manager;
        var sale = till.Example() with { BillDiscount = 33.33m };
        var price = await till.Site.AskAsync(new PriceSale(sale.Lines, sale.BillDiscount));
        Assert.Equal((new SaleTotal(33.33m, 1_966.67m, 314.67m, 2_281.34m), new SaleTotal(33.33m, 1_966.67m, 157.33m, 2_124.00m)), (price.Cash, price.Digital));

        var paid = new[]
        {
            await PayAsync(price.Cash, Till.Pay(PaymentMethod.Cash, price.Cash.Total)),
            await PayAsync(price.Digital, Till.Pay(PaymentMethod.Card, 1_000), Till.Pay(PaymentMethod.Raast, price.Digital.Total - 1_000)),
            await PayAsync(price.Cash, Till.Pay(PaymentMethod.Card, 1_000), Till.Pay(PaymentMethod.Cash, price.Cash.Total - 1_000)),
        };
        Assert.All(paid, p => Assert.Equal((p.Asked.Net, p.Asked.Tax, p.Asked.Total), (p.Done.Net, p.Done.Tax, p.Done.Total)));

        async Task<(SaleTotal Asked, CompletedSale Done)> PayAsync(SaleTotal asked, params Payment[] payments) =>
            (asked, await till.SendAsync(new CompleteSale(sale with { SaleId = Guid.NewGuid(), Lines = [.. sale.Lines.Select(l => l with { LineId = Guid.NewGuid() })], Payments = payments })));
    }

    [Theory]
    [OnEachDatabase]
    public async Task What_cannot_be_sold_has_no_price(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var line = Till.Line(till.Large, 1);
        Assert.Equal("sale.item-unknown", await RefusalAsync(line with { ItemId = Guid.NewGuid() }, 0));
        Assert.Equal("sale.tax-category-wrong", await RefusalAsync(line with { TaxCategory = "other" }, 0));
        Assert.Equal("bill.discount-too-large", await RefusalAsync(line, 1_801));

        async Task<string> RefusalAsync(SaleLine sold, decimal discount) => (await Assert.ThrowsAsync<Contracts.Commands.CommandRefusedException>(
            () => till.Site.AskAsync(new PriceSale([sold], discount)))).Code;
    }
}
