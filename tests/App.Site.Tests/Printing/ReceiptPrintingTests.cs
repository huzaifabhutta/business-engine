using System.Globalization;
using System.Net.Http.Json;
using App.Printing;
using App.Printing.Printers;
using App.Printing.Tests.Printers;
using App.Site.Printing;
using Engine.Contracts.Cash;
using Engine.Contracts.Orders;
using Engine.Contracts.Receipts;
using Engine.Contracts.Sales;
using Engine.Runtime.Settings;
using Modules.Restaurant;
using Modules.Restaurant.Kitchen;
using Modules.Restaurant.Menu;
using Modules.Restaurant.Tables;

namespace App.Site.Tests.Printing;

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

    [Theory]
    [InlineData("off", true)]
    [InlineData("no paper", true)]
    [InlineData("open", true)]
    [InlineData("cut off", false)]
    [InlineData("hangs", false)]
    [InlineData("runs out of paper", false)]
    public async Task Whatever_happens_to_a_printer_the_sale_stays_the_same(string trouble, bool comesLater)
    {
        var printer = new SimulatedPrinter();
        await using var node = await PrintingNode.OpenAsync();
        node.Node.Printing!.Save(new PrinterSettings([PrintingNode.Printer("Counter", printer.Port)], [], [node.Receipts("Counter")]));
        if (trouble == "off") await printer.DisposeAsync();
        if (trouble == "open") printer.IsOpen = true;
        if (trouble == "no paper") printer.PaperLeft = 0;
        if (trouble == "runs out of paper") printer.PaperLeft = 5_000;
        if (trouble == "cut off") printer.CutsOffAfter = 5_000;
        if (trouble == "hangs") printer.HangsAfter = 5_000;

        var (sales, receipts) = (new List<Guid>(), new List<Receipt>());
        for (var i = 0; i < 3; i++)
        {
            sales.Add(await node.SellAsync());
            receipts.Add(await node.Counter.SendAsync(new IssueReceipt(sales[^1], ReceiptMedium.Paper)));
        }

        await PrintingNode.UntilAsync(() => node.Node.Printing!.Problems.Count == 1, "Nobody noticed.");
        await printer.DisposeAsync();
        await using var repaired = new SimulatedPrinter(printer.Port);
        await PrintingNode.UntilAsync(() => repaired.Paper.Pieces.Count == (comesLater ? 3 : 2), "The receipts did not come out later.");
        await Task.Delay(200, Cancel);
        PrintingNode.AssertReceipt(receipts[comesLater ? 0 : 1], repaired.Paper.Pieces[0]);
        PrintingNode.AssertReceipt(receipts[2], repaired.Paper.Pieces[^1]);

        var saved = await node.Counter.AskAsync(new ListSales(null));
        Assert.Equal(sales.Order(), saved.Select(s => s.DocumentId).Order());
        Assert.All(saved, s => Assert.Equal((116m, DocumentKind.Sale), (s.Total, s.Kind)));
        Assert.All(receipts, r => Assert.Equal(1, r.CopyNumber));
    }

    [Fact]
    public async Task The_counter_goes_on_selling_while_a_printer_is_busy()
    {
        var printer = new BusyPrinter();
        await using var node = await PrintingNode.OpenAsync(connect: _ => printer);
        node.Node.Printing!.Save(new PrinterSettings([PrintingNode.Printer("Counter", 1)], [], [node.Receipts("Counter")]));
        await node.Counter.SendAsync(new IssueReceipt(await node.SellAsync(), ReceiptMedium.Paper));
        await printer.Started.Task.WaitAsync(TimeSpan.FromSeconds(8), Cancel);

        // It prints until the end of this test, and everything else is already done.
        for (var i = 0; i < 3; i++) await node.Counter.SendAsync(new IssueReceipt(await node.SellAsync(), ReceiptMedium.Paper));
        Assert.Equal(4, (await node.Counter.AskAsync(new ListSales(null))).Count);
        Assert.Equal(1, printer.Prints);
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
        await using var node = await PrintingNode.OpenAsync(change: t => t with { Drawer = TimeSpan.FromMilliseconds(300), Receipt = TimeSpan.FromMilliseconds(1_500) });
        node.Node.Printing!.Save(new PrinterSettings([PrintingNode.Printer("Counter", printer.Port)], [], [node.Receipts("Counter")]));
        await node.Counter.SendAsync(new IssueReceipt(await node.SellAsync(), ReceiptMedium.Paper));
        await Task.Delay(1_000, Cancel);
        var second = await node.Counter.SendAsync(new IssueReceipt(await node.SellAsync(), ReceiptMedium.Paper));
        await Task.Delay(700, Cancel);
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

    /// <summary>Never gets ready.</summary>
    private sealed class BusyPrinter : IPrinter
    {
        private int _prints;

        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public int Prints => Volatile.Read(ref _prints);

        public async Task<PrintResult> PrintAsync(
            IReadOnlyList<DotImage> pages, bool opensDrawer, Func<CancellationToken, Task> beforeStart, CancellationToken cancel)
        {
            Interlocked.Increment(ref _prints);
            await beforeStart(cancel);
            Started.TrySetResult();
            await Task.Delay(Timeout.Infinite, cancel);
            return new PrintResult(PrintOutcome.Printed, null);
        }
    }
}
