using System.Diagnostics;
using App.Printing;
using App.Printing.Printers;
using App.Site.Tests;
using Engine.Contracts.Jobs;
using Engine.Contracts.Modules;
using Engine.Contracts.Orders;
using Engine.Contracts.Receipts;
using Engine.Contracts.Sales;

namespace App.Site.Printing.Tests;

/// <summary>What the tests of printing need from a site.</summary>
internal static class PrintingNode
{
    public static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Karachi");

    private static readonly PrinterPatience Short = new(TimeSpan.FromMilliseconds(500), TimeSpan.FromMilliseconds(200), TimeSpan.FromMilliseconds(500));

    /// <summary>A site whose printers are tried again soon.</summary>
    public static async Task<TestNode> OpenAsync(
        Func<LinkedPrinter, ISpooler?, IPrinter>? connect = null, Func<PrintTimes, PrintTimes>? change = null, ISpooler? spooler = null, params IModule[] modules)
    {
        var node = await TestNode.OpenAsync(modules);
        var times = new PrintTimes { Retry = TimeSpan.FromMilliseconds(50), Stop = TimeSpan.FromMilliseconds(300) };
        node.Change = options => options with { Modules = modules, PrintTimes = change is null ? times : change(times), ConnectPrinter = connect ?? Connect, Spooler = spooler };
        await node.RestartAsync();
        return node;
    }

    private static IPrinter Connect(LinkedPrinter printer, ISpooler? spooler)
    {
        if (spooler is not null) return PrinterConnection.Create(printer, spooler);
        var (host, port) = PrinterConnection.Read(printer.Address);
        return new NetworkPrinter(host, port, Short);
    }

    public static LinkedPrinter Printer(string name, int port, string paper = "80mm") => new(name, $"127.0.0.1:{port}", paper);

    public static DestinationLink Jobs(string destination, string printer) => new(destination, printer, DateTimeOffset.MinValue);

    /// <summary>The counter prints here, and its drawer is connected.</summary>
    public static StationLink Receipts(this TestNode node, string printer) => new(node.Counter.Device, printer, true);

    public static Task<Guid> OrderAsync(this TestNode node, string destination, string title) =>
        node.Counter.SendAsync(new QueueJob(destination, title, [new JobLine(2, "چکن کڑاہی", "کم مرچ")]));

    public static async Task<Guid> SellAsync(this TestNode node, PaymentMethod method = PaymentMethod.Cash)
    {
        var line = new SaleLine(Guid.NewGuid(), node.Tea.ItemId, null, null, "Tea", 1, node.Tea.Price.Amount, 0, node.Tea.TaxCategory);
        var total = (await node.Counter.AskAsync(new PriceSale([line], 0)) is var price && method == PaymentMethod.Cash ? price.Cash : price.Digital).Total;
        var sale = new SaleDraft(Guid.NewGuid(), null, [line], 0, [new Payment(method, total, null)]);
        await node.Counter.SendAsync(new CompleteSale(sale));
        return sale.SaleId;
    }

    /// <summary>Makes an invoice that nobody has paid.</summary>
    public static async Task<Guid> InvoiceAsync(this TestNode node, PaymentMethod method)
    {
        var line = new SaleLine(Guid.NewGuid(), node.Tea.ItemId, null, null, "Tea", 1, node.Tea.Price.Amount, 0, node.Tea.TaxCategory);
        var order = new OrderDraft(Guid.NewGuid(), "counter", [line], new Fulfilment(FulfilmentMethod.Immediate, null, null, null), []);
        await node.Counter.SendAsync(new PlaceOrder(order));
        var price = await node.Counter.AskAsync(new PriceSale([line], 0));
        var total = (method == PaymentMethod.Cash ? price.Cash : price.Digital).Total;
        return (await node.Counter.SendAsync(new IssueInvoice(new SaleDraft(Guid.NewGuid(), order.OrderId, [line], 0, [new Payment(method, total, null)])))).SaleId;
    }

    /// <summary>The picture that must come out, except that a printer fills up the last byte of a row.</summary>
    public static void AssertPicture(IReadOnlyList<DotImage> expected, DotImage actual)
    {
        var page = Assert.Single(expected);
        Assert.Equal((page.BytesInRow, page.Height), (actual.BytesInRow, actual.Height));
        Assert.True(page.Rows(0, page.Height).SequenceEqual(actual.Rows(0, actual.Height)), "Something else came out.");
    }

    public static void AssertReceipt(Receipt receipt, DotImage actual, PaperSize? paper = null, IReadOnlyDictionary<string, string>? words = null) => AssertPicture(
        ReceiptPicture.Draw(receipt, new ReceiptLook(paper ?? PaperSize.Wide, Zone, words ?? new Dictionary<string, string>(), null)), actual);

    public static async Task UntilAsync(Func<bool> isTrue, string otherwise)
    {
        for (var started = Stopwatch.GetTimestamp(); !isTrue(); await Task.Delay(10, TestContext.Current.CancellationToken))
            Assert.True(Stopwatch.GetElapsedTime(started) < TimeSpan.FromSeconds(8), otherwise);
    }

    public static async Task UntilNothingWaitsAsync(this TestNode node)
    {
        for (var started = Stopwatch.GetTimestamp(); (await node.Counter.AskAsync(new ListWaitingJobs(null))).Count > 0; await Task.Delay(10, TestContext.Current.CancellationToken))
            Assert.True(Stopwatch.GetElapsedTime(started) < TimeSpan.FromSeconds(8), "Jobs still wait.");
    }
}
