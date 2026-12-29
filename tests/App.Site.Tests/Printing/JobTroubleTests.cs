using App.Printing;
using App.Printing.Printers;
using App.Printing.Tests.Printers;
using App.Site.Printing;
using Engine.Contracts.Jobs;

namespace App.Site.Tests.Printing;

public sealed class JobTroubleTests
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_job_that_was_cut_off_comes_again_and_says_Reprint(bool restarted)
    {
        await using var printer = new SimulatedPrinter();
        await using var node = await PrintingNode.OpenAsync();
        if (restarted) printer.HangsAfter = 5_000;
        else printer.CutsOffAfter = 5_000;
        node.Node.Printing!.Save(new PrinterSettings([PrintingNode.Printer("K", printer.Port)], [PrintingNode.Jobs("Kitchen", "K")], []));
        await node.OrderAsync("Kitchen", "Table 1");
        await PrintingNode.UntilAsync(() => printer.Received >= 5_000, "Nothing was sent.");

        // Somebody starts the computer again, or puts the cable back.
        if (restarted) await node.RestartAsync(() => printer.DisposeAsync().AsTask());
        else await PrintingNode.UntilAsync(() => node.Node.Printing!.Problems.Count == 1, "Nobody noticed.");
        await printer.DisposeAsync();
        await using var again = new SimulatedPrinter(printer.Port);
        await PrintingNode.UntilAsync(() => again.Paper.Pieces.Count == 1, "It did not come out again.");
        PrintingNode.AssertPicture(await JobPrintingTests.DrawAsync(node, "Table 1", JobState.MayHavePrinted), again.Paper.Pieces[0]);
        await node.UntilNothingWaitsAsync();
    }

    [Fact]
    public async Task A_job_that_never_gets_through_is_given_up_until_somebody_changes_something_and_the_next_one_follows()
    {
        var printer = new HalfwayPrinter();
        await using var node = await PrintingNode.OpenAsync(connect: (_, _) => printer);
        var settings = new PrinterSettings([PrintingNode.Printer("K", 1)], [PrintingNode.Jobs("Kitchen", "K")], []);
        node.Node.Printing!.Save(settings);
        await node.OrderAsync("Kitchen", "Table 1");
        await PrintingNode.UntilAsync(() => printer.Tries == 3, "It was not tried again.");
        await Task.Delay(300, Cancel);
        Assert.Equal(3, printer.Tries);

        await node.OrderAsync("Kitchen", "Table 2");
        await PrintingNode.UntilAsync(() => printer.Tries == 6, "The next job was forgotten.");
        printer.Works = true;
        node.Node.Printing!.Save(settings with { });
        await node.UntilNothingWaitsAsync();
        Assert.Equal(8, printer.Tries);
    }

    /// <summary>Breaks off each time, like one with a loose cable.</summary>
    private sealed class HalfwayPrinter : IPrinter
    {
        private int _tries;

        public int Tries => Volatile.Read(ref _tries);

        public bool Works { get; set; }

        public async Task<PrintResult> PrintAsync(
            IReadOnlyList<DotImage> pages, bool opensDrawer, Func<CancellationToken, Task> beforeStart, CancellationToken cancel)
        {
            await beforeStart(cancel);
            Interlocked.Increment(ref _tries);
            return Works ? new PrintResult(PrintOutcome.Printed, null) : new PrintResult(PrintOutcome.MayHavePrinted, PrinterProblem.Interrupted);
        }
    }
}
