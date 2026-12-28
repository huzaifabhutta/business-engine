using Engine.Contracts.Orders;
using Engine.Contracts.Sales;
using Engine.Core.Amounts;
using Engine.Core.Closing;
using Engine.Runtime.Cash;
using Engine.Runtime.Orders;
using Engine.Storage.Tests.Sales;

namespace Engine.Storage.Tests.Orders;

public sealed class OrderTests(PostgresServer server)
{
    private static readonly Payment Advance = Till.Pay(PaymentMethod.Cash, 500);

    [Theory]
    [OnEachDatabase]
    public async Task An_order_can_be_changed_and_becomes_one_sale(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var order = Draft(till);
        await till.SendAsync(new PlaceOrder(order));
        var changed = order with { Lines = [.. order.Lines, Till.Line(till.Small, 2)], Attributes = new Dictionary<string, string> { ["spot"] = "7" } };
        Assert.Equal(2, await till.SendAsync(new ChangeOrder(changed, 1)));

        var open = Assert.Single(await till.ReadAsync(t => t.Orders.ReadOpenAsync(CancellationToken.None)));
        Assert.Equal((2, "7", FulfilmentStatus.Accepted), (open.Content.Lines.Count, open.Content.Attributes!["spot"], open.Status));

        var sale = Sale(changed, Till.Pay(PaymentMethod.Cash, 2_204));
        Assert.Equal("order.lines-differ", await till.RefusalAsync(new CompleteSale(sale with { Lines = order.Lines })));
        await till.SendAsync(new CompleteSale(sale));

        var paid = await FindAsync(till, order.OrderId);
        Assert.Equal((sale.SaleId, FulfilmentStatus.Completed, false), (paid.SaleId, paid.Status, paid.IsOpen));
        Assert.Equal("order.finished", await till.RefusalAsync(new CompleteSale(sale with { SaleId = Guid.NewGuid() })));
        Assert.Equal("order.finished", await till.RefusalAsync(new ChangeOrder(changed, 3)));
        Assert.Empty(await till.ReadAsync(t => t.Orders.ReadOpenAsync(CancellationToken.None)));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Two_people_cannot_overwrite_each_others_change(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var order = Draft(till);
        await till.SendAsync(new PlaceOrder(order));
        await till.SendAsync(new ChangeOrder(order with { Lines = [Till.Line(till.Small, 9)] }, 1));

        Assert.Equal("order.changed-meanwhile", await till.RefusalAsync(new ChangeOrder(order, 1)));
        Assert.Equal(9, (await FindAsync(till, order.OrderId)).Content.Lines[0].Quantity);
    }

    [Theory]
    [OnEachDatabase]
    public async Task An_advance_counts_once_in_the_cash_and_is_part_of_the_payments(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var order = Draft(till) with { Advances = [Advance] };
        await till.SendAsync(new PlaceOrder(order));
        await till.SendAsync(new ChangeOrder(order with { Advances = [Advance, Till.Pay(PaymentMethod.Raast, 100)] }, 1));
        Assert.Equal("order.advance-changed", await till.RefusalAsync(new ChangeOrder(order with { Advances = [] }, 2)));

        // 1,800 and 16% tax are 2,088. The drawer already has 500 of it, and the bank 100.
        var sale = Sale(order, Advance, Till.Pay(PaymentMethod.Raast, 100), Till.Pay(PaymentMethod.Cash, 1_488));
        Assert.Equal("order.advance-missing", await till.RefusalAsync(new CompleteSale(sale with { Payments = [Till.Pay(PaymentMethod.Cash, 2_088)] })));
        await till.SendAsync(new CompleteSale(sale));

        Assert.Equal([(CashMovementKind.PaidIn, 500m), (CashMovementKind.Sale, 1_488m)], (await CashAsync(till)).Select(c => (c.Kind, c.Amount.Amount)).OrderBy(c => c.Amount));
        Assert.Equal(new Money(2_088), (await till.DocumentAsync(sale.SaleId))!.Total);
    }

    [Theory]
    [OnEachDatabase]
    public async Task Cancelling_needs_a_reason_and_gives_the_advance_back(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var order = Draft(till) with { Advances = [Advance] };
        await till.SendAsync(new PlaceOrder(order));

        Assert.Equal("order.reason-missing", await till.RefusalAsync(new ChangeFulfilment(order.OrderId, FulfilmentStatus.Cancelled, null, null)));
        await till.SendAsync(new ChangeFulfilment(order.OrderId, FulfilmentStatus.Cancelled, null, "Changed their mind"));

        Assert.Equal(new Money(0), CashClosing.Close(till.Site.Device, (await CashAsync(till)).Select(c => new CashMovement(c.HolderId, c.Kind, c.Amount)), Money.Zero).Expected);
        Assert.Equal("order.finished", await till.RefusalAsync(new CompleteSale(Sale(order, Advance))));
        Assert.Contains(await till.ReadAsync(t => t.Audit.ReadAsync(0, 100, CancellationToken.None)), e => e.DetailsJson.Contains("Changed their mind", StringComparison.Ordinal));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Cash_of_a_delivery_goes_to_the_person_who_has_the_goods(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var carrier = Guid.NewGuid();
        var order = Draft(till) with { Fulfilment = new Fulfilment(FulfilmentMethod.Delivery, till.Customer, "Street 1", null) };
        await till.SendAsync(new PlaceOrder(order));
        await till.SendAsync(new ChangeFulfilment(order.OrderId, FulfilmentStatus.Ready, null, null));
        await till.SendAsync(new ChangeFulfilment(order.OrderId, FulfilmentStatus.HandedOver, carrier, null));
        Assert.Equal("order.unpaid", await till.RefusalAsync(new ChangeFulfilment(order.OrderId, FulfilmentStatus.Completed, null, null)));

        await till.SendAsync(new CompleteSale(Sale(order, Till.Pay(PaymentMethod.Cash, 2_088))));
        Assert.Equal(FulfilmentStatus.Completed, await till.SendAsync(new ChangeFulfilment(order.OrderId, FulfilmentStatus.Completed, null, null)));

        Assert.Equal((carrier, new Money(2_088)), (await CashAsync(till)).Select(c => (c.HolderId, c.Amount)).Single());
    }

    [Theory]
    [OnEachDatabase]
    public async Task Wrong_orders_are_refused(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        var good = Draft(till);

        Assert.Equal("order.empty", await till.RefusalAsync(new PlaceOrder(good with { Lines = [] })));
        Assert.Equal("order.quantity-invalid", await till.RefusalAsync(new PlaceOrder(good with { Lines = [Till.Line(till.Small, 0)] })));
        Assert.Equal("order.advance-invalid", await till.RefusalAsync(new PlaceOrder(good with { Advances = [Advance with { Amount = 0 }] })));
        Assert.Equal("order.advance-on-credit", await till.RefusalAsync(new PlaceOrder(good with { Advances = [Till.Pay(PaymentMethod.CustomerCredit, 1)] })));
        Assert.Equal("order.address-missing", await till.RefusalAsync(new PlaceOrder(good with { Fulfilment = new Fulfilment(FulfilmentMethod.Delivery, null, null, null) })));
        Assert.Equal("order.unknown", await till.RefusalAsync(new ChangeOrder(good, 1)));
        await till.SendAsync(new PlaceOrder(good));
        Assert.Equal("order.exists", await till.RefusalAsync(new PlaceOrder(good)));
        Assert.Equal("order.step-impossible", await till.RefusalAsync(new ChangeFulfilment(good.OrderId, FulfilmentStatus.Completed, null, null)));
    }

    internal static OrderDraft Draft(Till till) =>
        new(Guid.NewGuid(), "counter", [Till.Line(till.Large, 1)], new Fulfilment(FulfilmentMethod.Immediate, null, null, null), []);

    internal static SaleDraft Sale(OrderDraft order, params Payment[] payments) => new(Guid.NewGuid(), order.OrderId, order.Lines, 0, payments);

    private static async Task<Order> FindAsync(Till till, Guid id) => (await till.ReadAsync(t => t.Orders.FindAsync(id, CancellationToken.None)))!;

    private static Task<IReadOnlyList<CashEntry>> CashAsync(Till till) => till.ReadAsync(t => t.Cash.ReadAsync(new DateOnly(2026, 12, 28), CancellationToken.None));
}
