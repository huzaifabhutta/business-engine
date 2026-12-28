using Engine.Contracts.Modules;
using Engine.Contracts.Orders;
using Engine.Contracts.Returns;
using Engine.Contracts.Sales;
using Engine.Storage.Tests.Modules;
using Engine.Storage.Tests.Sales;

namespace Engine.Storage.Tests.Orders;

public sealed class LineAttributeTests(PostgresServer server)
{
    [Theory]
    [OnEachDatabase]
    public async Task What_a_module_adds_to_a_line_stays_with_it_from_the_order_to_the_return(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var note = new Dictionary<string, string> { ["note"] = "بغیر نمک", ["place"] = "2" };
        var order = OrderTests.Draft(till) with { Lines = [Till.Line(till.Small, 1) with { Attributes = note }, Till.Line(till.Large, 1)] };
        await till.SendAsync(new PlaceOrder(order));

        var sale = OrderTests.Sale(order, Till.Pay(PaymentMethod.Cash, 2_146));
        var changed = sale with { Lines = [sale.Lines[0] with { Attributes = new Dictionary<string, string> { ["note"] = "More salt" } }, sale.Lines[1]] };
        Assert.Equal("order.lines-differ", await till.RefusalAsync(new CompleteSale(changed)));

        // The same content in another order, and none written as an empty list, are not a change.
        await till.SendAsync(new CompleteSale(sale with
        {
            Lines =
            [
                sale.Lines[0] with { Attributes = new Dictionary<string, string> { ["place"] = "2", ["note"] = "بغیر نمک" } },
                sale.Lines[1] with { Attributes = new Dictionary<string, string>(), UnitPrice = 1_800.00m },
            ],
        }));
        var returned = await till.SendAsync(new ReturnGoods(new ReturnDraft(
            Guid.NewGuid(), sale.SaleId, [new(sale.Lines[0].LineId, 1, false)], [Till.Pay(PaymentMethod.Cash, 58)], "Wrong")));

        var sold = (await till.DocumentAsync(sale.SaleId))!;
        Assert.Equal(note, sold.Lines[0].Attributes);
        Assert.Null(sold.Lines[1].Attributes);
        Assert.Equal(note, (await till.DocumentAsync(returned.SaleId))!.Lines[0].Attributes);
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_value_that_does_not_fit_is_refused_in_orders_and_sales(DatabaseKind kind)
    {
        await using var site = await TestSite.CreateAsync(kind, server);
        await site.InstallAsync(new FakeModule("fake", r => r.AddAttribute(new AttributeDefinition("length", AttributeKind.Number, null))));
        var till = await Till.OpenAsync(site, "fake");
        var line = Till.Line(till.Large, 1) with { Attributes = new Dictionary<string, string> { ["length"] = "long" } };
        var order = OrderTests.Draft(till);

        Assert.Equal("attribute.value-invalid", await till.RefusalAsync(new PlaceOrder(order with { Lines = [line] })));
        await till.SendAsync(new PlaceOrder(order));
        Assert.Equal("attribute.value-invalid", await till.RefusalAsync(new ChangeOrder(order with { Lines = [line] }, 1)));
        Assert.Equal("attribute.value-invalid", await till.RefusalAsync(new CompleteSale(
            new SaleDraft(Guid.NewGuid(), null, [line], 0, [Till.Pay(PaymentMethod.Cash, 2_088)]))));
    }
}
