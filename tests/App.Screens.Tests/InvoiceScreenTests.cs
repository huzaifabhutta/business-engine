using Engine.Contracts.Cash;
using Engine.Contracts.Orders;
using Engine.Contracts.Sales;
using Microsoft.Playwright;
using static App.Screens.Tests.PayScreenTests;

namespace App.Screens.Tests;

/// <summary>The guests get the printed invoice first and pay after it.</summary>
[Trait("Speed", "Slow")]
public sealed class InvoiceScreenTests(Browser browser)
{
    [Fact]
    public async Task The_table_waits_for_payment_after_the_invoice_until_somebody_notes_the_money()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var counter = await node.AddAsync("Sana", RestaurantNode.StaffPin, station: "2");
        var waiter = await node.AddAsync("Hamza", RestaurantNode.StaffPin);
        await PrintInvoiceAsync(counter, "4");
        await Assertions.Expect(Receipt(counter)).ToContainTextAsync("LHR-2-000001");
        await Assertions.Expect(Receipt(counter)).ToContainTextAsync("To be paid · Cash2088.00");
        await Assertions.Expect(Receipt(counter)).Not.ToContainTextAsync("DUPLICATE");
        await counter.PictureAsync("invoice-1-receipt");
        await counter.PressExactlyAsync("Done");

        // Everyone sees it, also at a device without a drawer. The menu does not open for this order any more.
        foreach (var device in new[] { counter, waiter })
        {
            await device.ShowTableAsync("4");
            await device.TableSaysAsync("4", "Awaiting payment, Rs 2,088, 0 min");
        }

        await counter.PictureAsync("invoice-2-floor");
        await Readable.CheckBothAsync(counter, "floor with an invoice", "invoice-2-floor-ur");
        await waiter.PressTableAsync("4");
        await waiter.SeesAsync("Awaiting payment");
        await waiter.SeesAsync("Payments are taken at the counter.");
        await Assertions.Expect(waiter.Page.GetByText("Cancel invoice")).ToHaveCountAsync(0);
        Assert.Empty((await node.Node.Counter.AskAsync(new ReadOpenDay())).Holders);

        await counter.PressTableAsync("4");
        await Assertions.Expect(Totals(counter).First).ToHaveAttributeAsync("aria-pressed", "true");
        await Assertions.Expect(counter.Page.GetByRole(AriaRole.Button, new() { Name = "Discount" })).ToHaveCountAsync(0);
        await counter.PictureAsync("invoice-3-pay");
        await Readable.CheckBothAsync(counter, "payment of an invoice", "invoice-3-pay-ur");
        await counter.PressExactlyAsync("Rs 2,500");
        await counter.PressAsync("Charge Rs 2,088");
        await Assertions.Expect(counter.Page.Locator(".change")).ToContainTextAsync("Rs 412");
        await counter.SeesAsync("The invoice is already printed.");
        await Assertions.Expect(Receipt(counter)).ToHaveCountAsync(0);
        await counter.PressExactlyAsync("Done");
        await counter.TableSaysAsync("4", "Free");
        await waiter.SeesAsync("This order was paid");

        var sale = Assert.Single(await SalesAsync(node));
        Assert.Equal((InvoiceState.Paid, 2_088m), (sale.State, sale.Total));
    }

    [Fact]
    public async Task Guests_who_pay_another_way_than_printed_get_a_new_invoice_with_the_right_tax()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var counter = await node.AddAsync("Sana", RestaurantNode.StaffPin, station: "2");
        await PrintInvoiceAsync(counter, "4");
        await counter.PressExactlyAsync("Done");
        await counter.PressTableAsync("4");
        await Assertions.Expect(counter.Page.Locator(".pay-panel .warning")).ToHaveCountAsync(0);
        await Totals(counter).Last.ClickAsync();
        await counter.SeesAsync("A new invoice replaces the printed one.");
        await counter.PictureAsync("invoice-4-other-way");
        await Readable.CheckBothAsync(counter, "another way of paying");
        await Totals(counter).Last.ClickAsync();
        await counter.PressAsync("Charge Rs 1,944");
        await Assertions.Expect(Receipt(counter)).ToContainTextAsync("Tax 8%");
        await Assertions.Expect(Receipt(counter)).Not.ToContainTextAsync("To be paid");
        await counter.PressExactlyAsync("Done");
        await counter.TableSaysAsync("4", "Free");

        // The old invoice and its credit note say that nobody paid them, and nothing of them can be refunded.
        await counter.GoToAsync("Orders");
        await Assertions.Expect(counter.Page.Locator(".bill")).ToHaveCountAsync(3);
        await Assertions.Expect(counter.Page.Locator(".bill .badge")).ToHaveTextAsync(["Cancelled", "Cancelled"]);
        await counter.PictureAsync("invoice-5-bills");
        await counter.PressAsync("LHR-2-000001");
        await Assertions.Expect(counter.Page.GetByRole(AriaRole.Button, new() { Name = "Reprint receipt" })).ToBeVisibleAsync();
        await Assertions.Expect(counter.Page.GetByRole(AriaRole.Button, new() { Name = "Select items to refund" })).ToHaveCountAsync(0);
        Assert.Equal(1_944, (await SalesAsync(node)).Single(s => s.State == InvoiceState.Paid || (s.State is null && s.Kind == DocumentKind.Sale)).Total);
    }

    [Fact]
    public async Task An_order_can_be_changed_again_once_its_invoice_is_cancelled_with_a_reason()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var counter = await node.AddAsync("Sana", RestaurantNode.StaffPin, station: "2");
        await PrintInvoiceAsync(counter, "4");
        await counter.PressExactlyAsync("Done");
        await counter.PressTableAsync("4");
        await counter.PressExactlyAsync("Cancel invoice");
        await counter.FillAsync("Reason for cancellation", "One more naan");
        await counter.PictureAsync("invoice-6-cancel");
        await Readable.CheckAsync(counter, "cancelling an invoice");
        await counter.Page.Locator("dialog button.danger").ClickAsync();
        await counter.SeesAsync("Invoice cancelled.");
        await counter.PressExactlyAsync("Tandoor");
        await counter.PressAsync("Naan Rs 40");
        await counter.PressAsync("Save order");
        await counter.PressExactlyAsync("Pay");
        await Assertions.Expect(Totals(counter).First).ToContainTextAsync("Rs 2,134.40");
        Assert.Null(Assert.Single(await node.Node.Counter.AskAsync(new ListOpenOrders())).Invoice);
    }

    [Fact]
    public async Task The_closing_of_the_day_names_every_invoice_that_nobody_paid()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var counter = await node.AddAsync("Sana", RestaurantNode.StaffPin, station: "2");
        await PrintInvoiceAsync(counter, "4");
        await counter.PressExactlyAsync("Done");
        await counter.GoToAsync("Cash drawer");
        await counter.SeesAsync("Invoices awaiting payment");
        await Assertions.Expect(counter.Page.Locator(".bill")).ToContainTextAsync("Table 4");
        await Assertions.Expect(counter.Page.Locator(".bill")).ToContainTextAsync("Rs 2,088");
        await counter.PictureAsync("invoice-7-cash");
        await Readable.CheckBothAsync(counter, "cash with an unpaid invoice", "invoice-7-cash-ur");
        await counter.PressExactlyAsync("Count cash");
        await counter.FillAsync("Counted total", "0");
        await counter.PressExactlyAsync("Submit count");
        await counter.PressExactlyAsync("Close day");
        await counter.Page.Locator("dialog button.main").ClickAsync();
        await counter.SeesAsync("is closed");
        await Assertions.Expect(counter.Page.Locator(".bill")).ToContainTextAsync("LHR-2-000001");
        await counter.PictureAsync("invoice-8-closed");

        // The guests come back the next day. From the list, it is one step to their payment.
        await counter.PressExactlyAsync("Start next day");
        await counter.Page.Locator("button.bill").ClickAsync();
        await counter.PressAsync("Charge Rs 2,088");
        await counter.SeesAsync("The invoice is already printed.");
        Assert.Empty((await node.Node.Counter.AskAsync(new ReadOpenDay())).DueInvoices);
    }

    [Theory]
    [InlineData("IssueInvoice")]
    [InlineData("ReceiveInvoicePayment")]
    public async Task A_lost_answer_makes_no_second_invoice_and_loses_no_change(string lost)
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var counter = await node.AddAsync("Sana", RestaurantNode.StaffPin, station: "2");
        await counter.Page.RouteAsync($"**/v1/commands/{lost}", async route =>
        {
            await route.FetchAsync();
            await route.AbortAsync();
        });
        await PrintInvoiceAsync(counter, "4");
        await Assertions.Expect(Receipt(counter)).ToContainTextAsync("LHR-2-000001");
        await counter.PressExactlyAsync("Done");
        await counter.PressTableAsync("4");
        await counter.PressExactlyAsync("Rs 2,500");
        await counter.PressAsync("Charge Rs 2,088");
        await Assertions.Expect(counter.Page.Locator(".change")).ToContainTextAsync("Rs 412");
        Assert.Equal(InvoiceState.Paid, Assert.Single(await SalesAsync(node)).State);
    }

    private static async Task PrintInvoiceAsync(Tablet counter, string table)
    {
        await OrderAsync(counter, table, "Chicken Karahi", "Full");
        await counter.PressExactlyAsync("Pay");
        await Totals(counter).First.ClickAsync();
        await counter.PressExactlyAsync("Print invoice");
    }

    private static Task<IReadOnlyList<SaleInfo>> SalesAsync(RestaurantNode node) => node.Node.Counter.AskAsync(new ListSales(null));
}
