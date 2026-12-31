using System.Globalization;
using System.Net.Http.Json;
using App.Printing;
using App.Printing.Tests.Printers;
using App.Site.Tests;
using Engine.Contracts.Cash;
using Engine.Contracts.Orders;
using Engine.Contracts.Receipts;
using Engine.Contracts.Sales;
using Engine.Runtime.Settings;
using Modules.Restaurant;
using Modules.Restaurant.Kitchen;
using Modules.Restaurant.Menu;
using Modules.Restaurant.Tables;

namespace App.Site.Printing.Tests;

public sealed class ReceiptPrintingTests
{
    /// <summary>Each opening tries both wires, because printers differ.</summary>
    private const int PulsesPerOpening = 2;

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_receipt_comes_out_at_the_printer_of_its_station_and_a_copy_says_Duplicate()
    {
        await using var printer = new SimulatedPrinter();
        await using var other = new SimulatedPrinter();
        await using var node = await PrintingNode.OpenAsync();
        var tablet = await node.AddTabletAsync();
        node.Node.Printing!.Save(new PrinterSettings(
            [PrintingNode.Printer("Counter", printer.Port, "58mm"), PrintingNode.Printer("Upstairs", other.Port)], [],
            [node.Receipts("Counter"), new StationLink(tablet.Device, "Upstairs", false)]));
        var sale = await node.SellAsync();

        var (id, issue) = (Guid.NewGuid(), new IssueReceipt(sale, ReceiptMedium.Paper));
        var first = await node.Counter.SendAsync(issue, id);
        await PrintingNode.UntilAsync(() => printer.Paper.Pieces.Count == 1, "No receipt came out.");
        PrintingNode.AssertReceipt(first, printer.Paper.Pieces[0], PaperSize.Narrow);

        // The browser got no answer and asks again. The paper is already there.
        await node.Counter.SendAsync(issue, id);
        var copy = await node.Counter.SendAsync(issue);
        await PrintingNode.UntilAsync(() => printer.Paper.Pieces.Count == 2, "No copy came out.");
        Assert.True(copy.IsDuplicate);
        PrintingNode.AssertReceipt(copy, printer.Paper.Pieces[1], PaperSize.Narrow);

        // The guest upstairs pays cash too, but the drawer is not there.
        var upstairs = await tablet.SendAsync(new IssueReceipt(await node.SellAsync(), ReceiptMedium.Paper));
        await PrintingNode.UntilAsync(() => other.Paper.Pieces.Count == 1, "Nothing came out upstairs.");
        PrintingNode.AssertReceipt(upstairs, other.Paper.Pieces[0]);
        Assert.Equal((2, PulsesPerOpening, 0), (printer.Paper.Pieces.Count, printer.Paper.DrawerPulses, other.Paper.DrawerPulses));
    }

    [Fact]
    public async Task What_was_paid_on_a_phone_comes_out_at_the_counter_and_opens_no_drawer()
    {
        await using var printer = new SimulatedPrinter();
        await using var node = await PrintingNode.OpenAsync();
        node.Node.Printing!.Save(new PrinterSettings([PrintingNode.Printer("Counter", printer.Port)], [], [node.Receipts("Counter")]));
        var bilal = await Collector.AddAsync(node, "Bilal");
        var sale = await bilal.TakeCashAsync(await bilal.LineAsync());
        var receipt = await bilal.Phone.SendAsync(new IssueReceipt(sale.SaleId, ReceiptMedium.Paper));
        await PrintingNode.UntilAsync(() => printer.Paper.Pieces.Count == 1, "No receipt came out.");
        PrintingNode.AssertReceipt(receipt, printer.Paper.Pieces[0]);
        Assert.Equal(0, printer.Paper.DrawerPulses);
    }

    [Fact]
    public async Task A_receipt_from_before_a_restart_is_not_printed_again_when_the_browser_asks_again()
    {
        await using var printer = new SimulatedPrinter();
        await using var node = await PrintingNode.OpenAsync();
        node.Node.Printing!.Save(new PrinterSettings([PrintingNode.Printer("Counter", printer.Port)], [], [node.Receipts("Counter")]));
        var (id, issue) = (Guid.NewGuid(), new IssueReceipt(await node.SellAsync(), ReceiptMedium.Paper));
        await node.Counter.SendAsync(issue, id);
        await PrintingNode.UntilAsync(() => printer.Paper.Pieces.Count == 1, "No receipt came out.");

        await node.RestartAsync();
        Assert.Equal(1, (await node.Counter.SendAsync(issue, id)).CopyNumber);
        var copy = await node.Counter.SendAsync(issue);
        await PrintingNode.UntilAsync(() => printer.Paper.Pieces.Count == 2, "No copy came out.");
        PrintingNode.AssertReceipt(copy, printer.Paper.Pieces[1]);
    }

    [Fact]
    public async Task The_drawer_opens_for_cash_and_not_for_a_card_or_a_copy()
    {
        await using var printer = new SimulatedPrinter();
        await using var node = await PrintingNode.OpenAsync();
        node.Node.Printing!.Save(new PrinterSettings([PrintingNode.Printer("Counter", printer.Port)], [], [node.Receipts("Counter")]));

        var (card, cash, digital) = (await node.SellAsync(PaymentMethod.Card), await node.SellAsync(), await node.SellAsync());
        await node.Counter.SendAsync(new IssueReceipt(card, ReceiptMedium.Paper));
        await PrintingNode.UntilAsync(() => printer.Paper.Pieces.Count == 1, "Nothing came out.");
        Assert.Equal(0, printer.Paper.DrawerPulses);

        await node.Counter.SendAsync(new IssueReceipt(cash, ReceiptMedium.Paper));
        await node.Counter.SendAsync(new IssueReceipt(cash, ReceiptMedium.Paper));
        await PrintingNode.UntilAsync(() => printer.Paper.Pieces.Count == 3, "Nothing came out.");
        Assert.Equal(PulsesPerOpening, printer.Paper.DrawerPulses);

        // The customer wants no paper, but the change still comes out of the drawer.
        await node.Counter.SendAsync(new IssueReceipt(digital, ReceiptMedium.Digital));
        await PrintingNode.UntilAsync(() => printer.Paper.DrawerPulses == 2 * PulsesPerOpening, "The drawer stayed closed.");
        Assert.Equal(3, printer.Paper.Pieces.Count);
    }

    [Fact]
    public async Task The_drawer_stays_closed_for_an_invoice_and_opens_when_its_cash_comes()
    {
        await using var printer = new SimulatedPrinter();
        await using var node = await PrintingNode.OpenAsync();
        node.Node.Printing!.Save(new PrinterSettings([PrintingNode.Printer("Counter", printer.Port)], [], [node.Receipts("Counter")]));

        var kept = await node.InvoiceAsync(PaymentMethod.Cash);
        var printed = await node.Counter.SendAsync(new IssueReceipt(kept, ReceiptMedium.Paper));
        await PrintingNode.UntilAsync(() => printer.Paper.Pieces.Count == 1, "Nothing came out.");
        PrintingNode.AssertReceipt(printed, printer.Paper.Pieces[0]);
        Assert.Equal((printed.Total, 0), (printed.Due, printer.Paper.DrawerPulses));
        await node.Counter.SendAsync(new ReceiveInvoicePayment(kept, [new Payment(PaymentMethod.Cash, printed.Total, null)], Guid.NewGuid()));
        await PrintingNode.UntilAsync(() => printer.Paper.DrawerPulses == PulsesPerOpening, "The drawer stayed closed.");

        // Another invoice takes the place of this one. The drawer opens once, with the receipt.
        var replaced = await node.InvoiceAsync(PaymentMethod.Card);
        var cash = (await node.Counter.AskAsync(new PriceInvoice(replaced))).Cash.Total;
        var paid = await node.Counter.SendAsync(new ReceiveInvoicePayment(replaced, [new Payment(PaymentMethod.Cash, cash, null)], Guid.NewGuid()));
        Assert.NotEqual(replaced, paid.SaleId);
        await node.Counter.SendAsync(new IssueReceipt(paid.SaleId, ReceiptMedium.Paper));
        await PrintingNode.UntilAsync(() => printer.Paper.DrawerPulses == 2 * PulsesPerOpening, "The drawer stayed closed.");
        await Task.Delay(200, Cancel);
        Assert.Equal(2 * PulsesPerOpening, printer.Paper.DrawerPulses);
    }

    [Fact]
    public async Task The_drawer_opens_without_a_sale_only_after_it_was_recorded()
    {
        await using var printer = new SimulatedPrinter();
        await using var node = await PrintingNode.OpenAsync();
        node.Node.Printing!.Save(new PrinterSettings([PrintingNode.Printer("Counter", printer.Port)], [], [node.Receipts("Counter")]));
        Assert.Equal("cash.reason-missing", (await node.Counter.RefusalAsync(new OpenDrawer(" "))).Code);
        await Task.Delay(200, Cancel);
        Assert.Equal(0, printer.Paper.DrawerPulses);

        var id = Guid.NewGuid();
        await node.Counter.SendAsync(new OpenDrawer("Change"), id);
        await node.Counter.SendAsync(new OpenDrawer("Change"), id);
        await PrintingNode.UntilAsync(() => printer.Paper.DrawerPulses == PulsesPerOpening, "The drawer stayed closed.");
        await Task.Delay(200, Cancel);
        Assert.Equal((PulsesPerOpening, 0), (printer.Paper.DrawerPulses, printer.Paper.Pieces.Count));
        Assert.Equal("Change", await node.ReadTextAsync("SELECT reason FROM exception_entries WHERE kind = 'DrawerOpened'"));
    }

    [Fact]
    public async Task What_comes_much_too_late_is_not_printed_and_opens_no_drawer()
    {
        var printer = new SimulatedPrinter { IsOpen = true };
        await using var node = await PrintingNode.OpenAsync(change: t => t with { Drawer = TimeSpan.FromMilliseconds(300), Receipt = TimeSpan.FromSeconds(2) });
        node.Node.Printing!.Save(new PrinterSettings([PrintingNode.Printer("Counter", printer.Port)], [], [node.Receipts("Counter")]));
        await node.Counter.SendAsync(new IssueReceipt(await node.SellAsync(), ReceiptMedium.Paper));

        // When the printer opens, the first one is a second too old, and the other one has a second left.
        await Task.Delay(2_000, Cancel);
        var second = await node.Counter.SendAsync(new IssueReceipt(await node.SellAsync(), ReceiptMedium.Paper));
        await Task.Delay(1_000, Cancel);
        printer.IsOpen = false;

        await PrintingNode.UntilAsync(() => printer.Paper.Pieces.Count == 1, "The newer receipt did not come out.");
        PrintingNode.AssertReceipt(second, printer.Paper.Pieces[0]);
        Assert.Equal(0, printer.Paper.DrawerPulses);
        await printer.DisposeAsync();
    }

    [Fact]
    public async Task Guests_at_a_table_get_their_food_ordered_in_the_kitchen_and_a_receipt_in_the_words_of_a_restaurant()
    {
        await using var kitchen = new SimulatedPrinter();
        await using var counter = new SimulatedPrinter();
        await using var node = await PrintingNode.OpenAsync(modules: new RestaurantModule());
        node.Node.Printing!.Save(new PrinterSettings(
            [PrintingNode.Printer("K", kitchen.Port), PrintingNode.Printer("C", counter.Port)], [PrintingNode.Jobs("Kitchen", "K")], [node.Receipts("C")]));
        await node.Counter.SendAsync(new ApplySettings(node.CreateSettings() with { Modules = ["restaurant"], Language = "ur" }));
        var (area, group) = (new Area(Guid.NewGuid(), "Hall", 1, true), new MenuGroup(Guid.NewGuid(), "Main", 1, true));
        var table = new Table(Guid.NewGuid(), area.AreaId, "7", 4, true);
        await node.Counter.SendAsync(new SaveArea(area));
        await node.Counter.SendAsync(new SaveTable(table));
        await node.Counter.SendAsync(new SaveMenuGroup(group));
        var size = new DishSize(Guid.NewGuid(), "Cup", 100);
        await node.Counter.SendAsync(new SaveDish(new Dish(node.Tea.ItemId, group.GroupId, 1, true, [size])));
        await node.Counter.SendAsync(new SavePlace(new Place(Guid.NewGuid(), "Kitchen", 1, true, true, true, [group.GroupId])));

        var line = new SaleLine(Guid.NewGuid(), node.Tea.ItemId, size.SizeId, null, "Tea", 1, node.Tea.Price.Amount, 0, node.Tea.TaxCategory);
        var order = new OrderDraft(Guid.NewGuid(), "dine-in", [line], new Fulfilment(FulfilmentMethod.Immediate, null, null, null), [],
            new Dictionary<string, string> { ["table"] = table.TableId.ToString("D", CultureInfo.InvariantCulture) });
        await node.Counter.SendAsync(new PlaceOrder(order));
        await PrintingNode.UntilAsync(() => kitchen.Paper.Pieces.Count == 1, "The kitchen knows nothing.");

        var sale = new SaleDraft(Guid.NewGuid(), order.OrderId, order.Lines, 0, [new Payment(PaymentMethod.Cash, 116, null)]);
        await node.Counter.SendAsync(new CompleteSale(sale));
        var receipt = await node.Counter.SendAsync(new IssueReceipt(sale.SaleId, ReceiptMedium.Paper));
        await PrintingNode.UntilAsync(() => counter.Paper.Pieces.Count == 1, "No receipt came out.");
        Assert.NotEmpty(receipt.Notes);
        using var answer = await node.Counter.SendAsync(HttpMethod.Get, "/v1/site?language=ur");
        var labels = (await answer.Content.ReadFromJsonAsync<System.Text.Json.Nodes.JsonObject>(Cancel))!["result"]!["labels"]!.AsObject().ToDictionary(p => p.Key, p => (string)p.Value!);
        PrintingNode.AssertReceipt(receipt, counter.Paper.Pieces[0], words: labels);
        Assert.Contains(receipt.Notes, n => labels.GetValueOrDefault(n.Label, n.Label) != n.Label);
        Assert.Single(kitchen.Paper.Pieces);
    }
}
