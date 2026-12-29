using App.Printing;
using App.Printing.Printers;
using App.Printing.Tests.Printers;
using App.Site.Printing;
using Engine.Contracts.Receipts;
using Engine.Contracts.Sales;

namespace App.Site.Tests.Printing;

public sealed class PrinterTroubleTests
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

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
        await using var node = await PrintingNode.OpenAsync(connect: (_, _) => printer);
        node.Node.Printing!.Save(new PrinterSettings([PrintingNode.Printer("Counter", 1)], [], [node.Receipts("Counter")]));
        await node.Counter.SendAsync(new IssueReceipt(await node.SellAsync(), ReceiptMedium.Paper));
        await printer.Started.Task.WaitAsync(TimeSpan.FromSeconds(8), Cancel);

        // It prints until the end of this test, and everything else is already done.
        for (var i = 0; i < 3; i++) await node.Counter.SendAsync(new IssueReceipt(await node.SellAsync(), ReceiptMedium.Paper));
        Assert.Equal(4, (await node.Counter.AskAsync(new ListSales(null))).Count);
        Assert.Equal(1, printer.Prints);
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
