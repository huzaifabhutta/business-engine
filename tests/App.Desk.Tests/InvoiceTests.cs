using App.Desk.Parts;
using Engine.Contracts.Cash;
using Engine.Contracts.Orders;
using Engine.Contracts.Sales;

namespace App.Desk.Tests;

/// <summary>The guests get the printed invoice first and pay after it.</summary>
public sealed class InvoiceTests
{
    [Fact]
    public async Task The_table_waits_for_payment_after_the_invoice_until_somebody_notes_the_money()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await PayTests.OpenBillAsync(node, "karahi chicken");

        // Nobody said yet how the guests pay, and the tax depends on it.
        await cashier.PressInVainAsync(DeskKey.ControlP);
        await cashier.PressAsync(DeskKey.F5, DeskKey.ControlP);
        await cashier.SeesAsync("== Receipt LHR-2-000001 ==");
        await cashier.SeesAsync("Awaiting payment Rs 2,088");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("4 · Awaiting payment · 0 min · Rs 2,088 · To pay");
        Assert.Empty((await node.Counter.AskAsync(new ReadOpenDay())).Holders);

        // Opening the table goes to its payment, with what the guests said before.
        await OpenInvoiceAsync(cashier);
        await cashier.SeesAsync("LHR-2-000001");
        await cashier.SeesAsync("Enter Charge Rs 2,088");
        Assert.DoesNotContain("Discount", await cashier.ReadAsync(), StringComparison.Ordinal);
        await cashier.GoToAsync("Cash received");
        await cashier.TypeAsync("2,500");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("Change due Rs 412");
        await cashier.SeesAsync("The invoice is already printed.");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("4 · Free");
        var sale = Assert.Single(await PayTests.SalesAsync(node));
        Assert.Equal((InvoiceState.Paid, 2_088m), (sale.State, sale.Total));
    }

    [Fact]
    public async Task Guests_who_pay_another_way_than_printed_get_a_new_invoice_with_the_right_tax()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await PayTests.OpenBillAsync(node, "karahi chicken");
        await cashier.PressAsync(DeskKey.F5, DeskKey.ControlP, DeskKey.Enter);
        await OpenInvoiceAsync(cashier);
        Assert.DoesNotContain("A new invoice", await cashier.ReadAsync(), StringComparison.Ordinal);
        await cashier.PressAsync(DeskKey.F6);
        await cashier.SeesAsync("A new invoice replaces the printed one.");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("== Receipt LHR-2-");
        await cashier.SeesAsync("Total Rs 1,944");
        var sales = await PayTests.SalesAsync(node);
        Assert.Equal(3, sales.Count);
        Assert.Equal(InvoiceState.Cancelled, sales.Single(s => s.InvoiceNumber == "LHR-2-000001").State);
        Assert.Empty(await node.Counter.AskAsync(new ListOpenOrders()));
    }

    [Fact]
    public async Task Several_payments_that_were_planned_come_back_as_they_were()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await PayTests.OpenBillAsync(node, "karahi chicken");
        await cashier.PressAsync(DeskKey.F7);
        await cashier.GoToAsync("Payment 1");
        await cashier.ReplaceAsync("500");
        await cashier.SeesAsync("Payment 2: [1588]");
        await cashier.GoToAsync("Method of payment 2");
        await cashier.PressAsync(DeskKey.Right);
        await cashier.PressAsync(DeskKey.ControlP, DeskKey.Enter);
        await OpenInvoiceAsync(cashier);
        await cashier.SeesAsync("Payment 1: [500]");
        await cashier.SeesAsync("Payment 2: [1588]");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("The invoice is already printed.");
        var received = Assert.Single(await PayTests.SalesAsync(node));
        Assert.Equal([new(PaymentMethod.Cash, 500, null), new(PaymentMethod.Card, 1_588, null)], received.Payments);
    }

    [Fact]
    public async Task An_order_can_be_changed_again_once_its_invoice_is_cancelled_with_a_reason()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await PayTests.OpenBillAsync(node, "karahi chicken");
        await cashier.PressAsync(DeskKey.F5, DeskKey.ControlP, DeskKey.Enter);
        await OpenInvoiceAsync(cashier);
        await cashier.PressAsync(DeskKey.F8);
        await cashier.PressInVainAsync(DeskKey.Enter);
        await cashier.TypeAsync("One more naan");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("Invoice cancelled.");
        await cashier.SeesAsync("== Table 4 ==");
        await cashier.AddAsync("naan");
        await cashier.PressAsync(DeskKey.F5, DeskKey.F6);
        await cashier.SeesAsync("Cash · including Rs 294.40 tax · Rs 2,134.40");
    }

    [Fact]
    public async Task The_closing_of_the_day_names_every_invoice_that_nobody_paid()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await PayTests.OpenBillAsync(node, "karahi chicken");
        await cashier.PressAsync(DeskKey.F5, DeskKey.ControlP, DeskKey.Enter, DeskKey.F4);
        await cashier.SeesAsync("Table 4 · LHR-2-000001");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.GoToAsync("Counted total");
        await cashier.ReplaceAsync("0");
        await cashier.PressAsync(DeskKey.Enter, DeskKey.F8, DeskKey.Enter);
        await cashier.SeesAsync("is closed");
        await cashier.SeesAsync("Table 4 · LHR-2-000001");

        // The guests come back the next day. From the list, it is one step to their payment.
        await cashier.PressAsync(DeskKey.F5);
        await cashier.GoToAsync("Invoices awaiting payment");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("== Pay: Table 4 ==");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("The invoice is already printed.");
        Assert.Empty((await node.Counter.AskAsync(new ReadOpenDay())).DueInvoices);
    }

    [Theory]
    [InlineData("IssueInvoice")]
    [InlineData("ReceiveInvoicePayment")]
    public async Task A_lost_answer_makes_no_second_invoice_and_loses_no_change(string lost)
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        using var line = new BadLine { Only = lost };
        await using var cashier = await PayTests.OpenBillAsync(await Cashier.SignInAsync(node, "Sana", station: "2", line: line), "naan");
        line.Lost = 3;
        await cashier.PressAsync(DeskKey.F5, DeskKey.ControlP);
        await cashier.SeesAsync("== Receipt LHR-2-000001 ==");
        await cashier.PressAsync(DeskKey.Enter);
        await OpenInvoiceAsync(cashier);
        await cashier.GoToAsync("Cash received");
        await cashier.TypeAsync("50");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("Change due Rs 3.60");
        Assert.Equal(InvoiceState.Paid, Assert.Single(await PayTests.SalesAsync(node)).State);
    }

    private static async Task OpenInvoiceAsync(Cashier cashier)
    {
        await cashier.PressAsync(DeskKey.F1);
        await cashier.TypeAsync("4");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("== Pay: Table 4 ==");
    }
}
