using System.Globalization;
using App.Printing;
using App.Printing.Printers;
using App.Printing.Tests.Printers;
using App.Site.Printing;
using Engine.Contracts.Jobs;

namespace App.Site.Tests.Printing;

public sealed class JobPrintingTests
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Each_job_comes_out_once_at_the_printer_of_its_destination()
    {
        await using var kitchen = new SimulatedPrinter();
        await using var bar = new SimulatedPrinter();
        await using var node = await PrintingNode.OpenAsync();
        node.Node.Printing!.Save(new PrinterSettings(
            [PrintingNode.Printer("K", kitchen.Port), PrintingNode.Printer("B", bar.Port, "58mm")],
            [PrintingNode.Jobs("Kitchen", "K"), PrintingNode.Jobs("Bar", "B")], []));

        foreach (var (destination, title) in new[] { ("Kitchen", "Table 1"), ("Bar", "Bill 4"), ("Garden", "Table 9"), ("Kitchen", "Table 2") })
            await node.OrderAsync(destination, title);

        await PrintingNode.UntilAsync(() => kitchen.Paper.Pieces.Count == 2 && bar.Paper.Pieces.Count == 1, "Not everything came out.");
        await node.RestartAsync();
        await node.OrderAsync("Kitchen", "Table 3");
        await PrintingNode.UntilAsync(() => kitchen.Paper.Pieces.Count == 3, "The links are gone after the restart.");

        // Nobody has a printer in the garden, so that one still waits. Nothing else came out twice.
        await PrintingNode.UntilAsync(() => node.Counter.AskAsync(new ListWaitingJobs(null)).Result.Count == 1, "The queue is wrong.");
        Assert.Equal("Garden", (await node.Counter.AskAsync(new ListWaitingJobs(null))).Single().Content.Destination);
        Assert.Equal((3, 1), (kitchen.Paper.Pieces.Count, bar.Paper.Pieces.Count));
        PrintingNode.AssertPicture(await DrawAsync(node, "Table 1", JobState.Waiting), kitchen.Paper.Pieces[0]);
        PrintingNode.AssertPicture(await DrawAsync(node, "Table 2", JobState.Waiting), kitchen.Paper.Pieces[1]);
        PrintingNode.AssertPicture(await DrawAsync(node, "Bill 4", JobState.Waiting, PaperSize.Narrow), bar.Paper.Pieces[0]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_job_waits_while_its_printer_is_off_and_then_comes_out_as_the_first_copy(bool restarted)
    {
        await using var node = await PrintingNode.OpenAsync();
        var port = await LinkToPrinterThatIsOffAsync(node);
        await node.OrderAsync("Kitchen", "Table 1");
        await PrintingNode.UntilAsync(() => node.Node.Printing!.Problems.Values.SequenceEqual([PrinterProblem.Off]), "Nobody noticed that it is off.");
        var waiting = Assert.Single(await node.Counter.AskAsync(new ListWaitingJobs("Kitchen")));
        Assert.Equal(JobState.Waiting, waiting.State);
        if (restarted) await node.RestartAsync();

        await using var printer = new SimulatedPrinter(port);
        await PrintingNode.UntilAsync(() => printer.Paper.Pieces.Count == 1, "It did not come out.");
        PrintingNode.AssertPicture(JobPicture.Draw(waiting, PaperSize.Wide, PrintingNode.Zone), printer.Paper.Pieces[0]);
        await node.UntilNothingWaitsAsync();
        Assert.Empty(node.Node.Printing!.Problems);
    }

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
        PrintingNode.AssertPicture(await DrawAsync(node, "Table 1", JobState.MayHavePrinted), again.Paper.Pieces[0]);
        await node.UntilNothingWaitsAsync();
    }

    [Fact]
    public async Task A_job_that_never_gets_through_is_given_up_until_somebody_changes_something_and_the_next_one_follows()
    {
        var printer = new HalfwayPrinter();
        await using var node = await PrintingNode.OpenAsync(connect: _ => printer);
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

    [Fact]
    public async Task Jobs_from_before_the_printer_was_linked_are_left_alone()
    {
        await using var printer = new SimulatedPrinter();
        await using var node = await PrintingNode.OpenAsync();
        var old = await node.OrderAsync("Kitchen", "Last month");
        var since = DateTimeOffset.UtcNow;
        node.Node.Printing!.Save(new PrinterSettings([PrintingNode.Printer("K", printer.Port)], [new DestinationLink("Kitchen", "K", since), PrintingNode.Jobs("Bar", "K")], []));
        await node.OrderAsync("Kitchen", "Now");
        await PrintingNode.UntilAsync(() => printer.Paper.Pieces.Count == 1, "Nothing came out.");
        await Task.Delay(200, Cancel);
        Assert.Equal([old], (await node.Counter.AskAsync(new ListWaitingJobs(null))).Select(j => j.JobId));
        Assert.Single(printer.Paper.Pieces);
    }

    [Fact]
    public async Task A_file_of_printers_that_nobody_can_read_does_not_stop_the_shop()
    {
        await using var node = await PrintingNode.OpenAsync();
        await node.RestartAsync(() => File.WriteAllTextAsync(Path.Combine(node.Folder, "printers.json"), "{ half", Cancel));
        await node.SellAsync();
        Assert.Empty(node.Node.Printing!.Settings.Printers);
        await node.Node.DisposeAsync();
        Assert.Contains("cannot be read, so nothing is printed", node.ReadLogs(), StringComparison.Ordinal);
        await node.RestartOnNewAddressAsync();
    }

    private static async Task<int> LinkToPrinterThatIsOffAsync(TestNode node)
    {
        int port;
        await using (var printer = new SimulatedPrinter()) port = printer.Port;
        node.Node.Printing!.Save(new PrinterSettings([PrintingNode.Printer("K", port)], [PrintingNode.Jobs("Kitchen", "K")], []));
        return port;
    }

    /// <summary>How the paper of a job must look, with the time at which it was ordered.</summary>
    private static async Task<IReadOnlyList<DotImage>> DrawAsync(TestNode node, string title, JobState state, PaperSize? paper = null)
    {
        var (at, destination) = (await ReadAsync("queued_at"), await ReadAsync("destination"));
        var content = new QueueJob(destination, title, [new JobLine(2, "چکن کڑاہی", "کم مرچ")]);
        return JobPicture.Draw(new JobInfo(Guid.Empty, content, state, DateTimeOffset.Parse(at, CultureInfo.InvariantCulture)), paper ?? PaperSize.Wide, PrintingNode.Zone);

        async Task<string> ReadAsync(string column) => (await node.ReadTextAsync($"SELECT {column} FROM jobs WHERE title = '{title}'"))!;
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
