using Engine.Contracts.Cash;
using Engine.Contracts.Devices;
using Engine.Contracts.Orders;
using Engine.Contracts.Receipts;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Contracts.Settings;
using Engine.Runtime.Settings;
using Engine.Storage.Tests.Orders;
using Engine.Storage.Tests.Sales;

namespace Engine.Storage.Tests.Cash;

/// <summary>Payments that somebody takes away from the counter.</summary>
public sealed class CollectingTests(PostgresServer server)
{
    private static readonly DateOnly Today = new(2026, 12, 28);

    [Theory]
    [OnEachDatabase]
    public async Task Somebody_without_a_drawer_takes_cash_for_an_order_and_holds_it(DatabaseKind kind)
    {
        await using var floor = await Floor.OpenAsync(kind, server);
        var sale = OrderTests.Sale(await floor.OrderAsync(), Till.Pay(PaymentMethod.Cash, 2_088));
        var done = await floor.Till.SendAsync(new CompleteSale(sale));

        // The number is one of the counter, which goes on counting after it.
        floor.GoToCounter();
        var next = await floor.Till.SendAsync(new CompleteSale(floor.Till.Example(Till.Pay(PaymentMethod.Cash, 2_204))));
        Assert.Equal(NumberOf(done) + 1, NumberOf(next));
        Assert.Equal(done.InvoiceNumber[..^6], next.InvoiceNumber[..^6]);
        Assert.Equal((2_088m, 2_204m), (await floor.ExpectedAsync(floor.Bilal, Today), await floor.ExpectedAsync(floor.Counter, Today)));
        Assert.Empty(await floor.Till.Site.AskAsync(new ListOpenOrders()));
    }

    [Theory]
    [OnEachDatabase]
    public async Task An_invoice_can_come_first_and_a_card_payment_is_no_cash(DatabaseKind kind)
    {
        await using var floor = await Floor.OpenAsync(kind, server);
        var invoice = await floor.Till.SendAsync(new IssueInvoice(OrderTests.Sale(await floor.OrderAsync(), Till.Pay(PaymentMethod.Card, 1_944))));
        var receipt = await floor.Till.SendAsync(new IssueReceipt(invoice.SaleId, ReceiptMedium.Paper));
        Assert.Equal((1_944m, floor.Counter), (receipt.Due, receipt.CounterId));
        await floor.Till.SendAsync(new ReceiveInvoicePayment(invoice.SaleId, [new Payment(PaymentMethod.Card, 1_944, "4417")], Guid.NewGuid()));
        Assert.Equal(0, (await floor.Till.Site.AskAsync(new ReadOwnCash())).Amount);

        // The guests changed their mind: another rate, so another invoice.
        var other = await floor.Till.SendAsync(new IssueInvoice(OrderTests.Sale(await floor.OrderAsync(), Till.Pay(PaymentMethod.Card, 1_944))));
        var paid = await floor.Till.SendAsync(new ReceiveInvoicePayment(other.SaleId, [Till.Pay(PaymentMethod.Cash, 2_088)], Guid.NewGuid()));
        Assert.NotEqual(other.InvoiceNumber, paid.InvoiceNumber);
        Assert.Equal(2_088, (await floor.Till.Site.AskAsync(new ReadOwnCash())).Amount);
    }

    [Theory]
    [OnEachDatabase]
    public async Task Nothing_else_of_a_counter_is_possible(DatabaseKind kind)
    {
        await using var floor = await Floor.OpenAsync(kind, server);
        var till = floor.Till;
        var order = await floor.OrderAsync();
        Assert.Equal("payment.order-missing", await till.RefusalAsync(new CompleteSale(till.Example(Till.Pay(PaymentMethod.Cash, 2_204)))));
        Assert.Equal("payment.credit-at-counter", await till.RefusalAsync(new CompleteSale(
            OrderTests.Sale(order, Till.Pay(PaymentMethod.CustomerCredit, 2_088)) with { ContactId = till.Customer })));

        // Even a small discount needs somebody who may give one.
        Assert.NotNull(await till.RefusalAsync(new CompleteSale(OrderTests.Sale(order, Till.Pay(PaymentMethod.Cash, 2_076.40m)) with { BillDiscount = 10 })));
        Assert.Equal("permission.missing", await till.RefusalAsync(new OpenDrawer("Change")));
        Assert.Equal("permission.missing", await till.RefusalAsync(new MoveCash(floor.Bilal, CashMoveKind.PaidOut, 10, "Tea")));
        Assert.Equal("permission.missing", await till.RefusalAsync(new ReceiveCash(floor.Bilal, 1, 1)));

        // Receipts of others are not theirs to print.
        floor.GoToCounter();
        var sale = till.Example(Till.Pay(PaymentMethod.Cash, 2_204));
        await till.SendAsync(new CompleteSale(sale));
        floor.GoToPhone();
        Assert.Equal("permission.missing", await till.RefusalAsync(new IssueReceipt(sale.SaleId, ReceiptMedium.Paper)));

        // At the counter, somebody who does not work there pays nothing into its drawer.
        floor.GoToCounter(StaffRole.Assistant);
        Assert.Equal("permission.missing", await till.RefusalAsync(new CompleteSale(OrderTests.Sale(order, Till.Pay(PaymentMethod.Cash, 2_088)))));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Whoever_received_the_money_for_an_invoice_of_the_counter_can_print_its_receipt(DatabaseKind kind)
    {
        await using var floor = await Floor.OpenAsync(kind, server);
        var order = await floor.OrderAsync();
        floor.GoToCounter();
        var invoice = await floor.Till.SendAsync(new IssueInvoice(OrderTests.Sale(order, Till.Pay(PaymentMethod.Cash, 2_088))));
        floor.GoToPhone();
        await floor.Till.SendAsync(new ReceiveInvoicePayment(invoice.SaleId, [Till.Pay(PaymentMethod.Cash, 2_088)], Guid.NewGuid()));
        Assert.Equal(floor.Counter, (await floor.Till.SendAsync(new IssueReceipt(invoice.SaleId, ReceiptMedium.Paper))).CounterId);
    }

    [Theory]
    [OnEachDatabase]
    public async Task Switched_off_nobody_takes_money_away_from_the_counter(DatabaseKind kind)
    {
        await using var floor = await Floor.OpenAsync(kind, server);
        var held = await floor.CollectAsync();
        floor.GoToCounter(StaffRole.Owner);
        Assert.Equal("module.in-use", await floor.Till.RefusalAsync(new SwitchPart(EngineParts.Collecting, false)));
        await floor.Till.SendAsync(new ReceiveCash(floor.Bilal, 2_088, 2_088));
        await floor.Till.SendAsync(new SwitchPart(EngineParts.Collecting, false));

        foreach (var role in new[] { StaffRole.Assistant, StaffRole.Operator })
        {
            floor.GoToPhone(role);
            var order = await floor.OrderAsync();
            Assert.Equal(
                role == StaffRole.Assistant ? "module.off" : "device.no-station",
                await floor.Till.RefusalAsync(new CompleteSale(OrderTests.Sale(order, Till.Pay(PaymentMethod.Cash, 2_088)))));
        }

        // The receipts of before stay readable at the counter.
        floor.GoToCounter();
        Assert.Null((await floor.Till.SendAsync(new IssueReceipt(held.SaleId, ReceiptMedium.Paper))).CounterId);
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_display_takes_no_money(DatabaseKind kind)
    {
        await using var floor = await Floor.OpenAsync(kind, server);
        var order = await floor.OrderAsync();
        floor.GoToCounter(StaffRole.Owner);
        await floor.Till.SendAsync(new ApproveDevice(floor.Phone, null, DeviceUse.Display));
        floor.GoToPhone();
        Assert.Equal("permission.missing", await floor.Till.RefusalAsync(new CompleteSale(OrderTests.Sale(order, Till.Pay(PaymentMethod.Cash, 2_088)))));
    }

    private static int NumberOf(CompletedSale sale) => int.Parse(sale.InvoiceNumber[^6..], System.Globalization.CultureInfo.InvariantCulture);
}
