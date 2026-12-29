using System.Diagnostics;
using App.Printing.Printers;

namespace App.Printing.Tests.Printers;

public sealed class SpooledPrinterTests
{
    private const string Name = "EPSON TM-T20III Receipt";
    private static readonly PrinterPatience Short = new(TimeSpan.FromSeconds(1), TimeSpan.FromMilliseconds(300), TimeSpan.FromMilliseconds(500));
    private static readonly DotImage Receipt = new(576, [.. Enumerable.Range(0, 72 * 900).Select(i => (byte)(i * 7))]);
    private int _starts;

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_receipt_comes_out_once_and_whole_and_the_drawer_opens()
    {
        var spooler = new SimulatedSpooler(Name);
        Assert.Equal(new PrintResult(PrintOutcome.Printed, null), await PrintAsync(spooler, opensDrawer: true));
        Assert.Equal(Receipt.ToPng(), Assert.Single(spooler.Paper.Pieces).ToPng());
        Assert.Equal((2, 1, 0), (spooler.Paper.DrawerPulses, _starts, spooler.Waiting));
    }

    [Theory]
    [InlineData(PrinterProblem.Off)]
    [InlineData(PrinterProblem.NoPaper)]
    [InlineData(PrinterProblem.Open)]
    public async Task Nothing_is_put_into_the_queue_of_a_printer_that_is_not_ready(PrinterProblem problem)
    {
        var spooler = new SimulatedSpooler(Name) { Problem = problem };
        Assert.Equal(new PrintResult(PrintOutcome.NotStarted, problem), await PrintAsync(spooler));
        Assert.Equal((0, 0, 0), (_starts, spooler.Waiting, spooler.Paper.Pieces.Count));
    }

    [Fact]
    public async Task A_printer_that_was_removed_from_the_computer_is_off() =>
        Assert.Equal(new PrintResult(PrintOutcome.NotStarted, PrinterProblem.Off), await PrintAsync(new SimulatedSpooler("Another one")));

    [Theory]
    [InlineData(0, null, PrintOutcome.NotStarted, PrinterProblem.Off)]
    [InlineData(0, PrinterProblem.NoPaper, PrintOutcome.NotStarted, PrinterProblem.NoPaper)]
    [InlineData(20_000, null, PrintOutcome.MayHavePrinted, PrinterProblem.Interrupted)]
    [InlineData(20_000, PrinterProblem.NoPaper, PrintOutcome.MayHavePrinted, PrinterProblem.NoPaper)]
    public async Task What_does_not_get_through_in_time_is_taken_back_and_never_comes_out_hours_later(int stopsAfter, PrinterProblem? late, PrintOutcome outcome, PrinterProblem problem)
    {
        var spooler = new SimulatedSpooler(Name) { StopsAfter = stopsAfter, LateProblem = late };
        var start = Stopwatch.GetTimestamp();
        Assert.Equal(new PrintResult(outcome, problem), await PrintAsync(spooler));
        Assert.InRange(Stopwatch.GetElapsedTime(start), TimeSpan.FromMilliseconds(450), TimeSpan.FromSeconds(3));
        Assert.Equal(0, spooler.Waiting);
    }

    [Fact]
    public async Task A_queue_that_takes_nothing_prints_nothing() =>
        Assert.Equal(new PrintResult(PrintOutcome.NotStarted, PrinterProblem.Off), await PrintAsync(new SimulatedSpooler(Name) { RefusesAll = true }));

    [Fact]
    public async Task Nothing_is_printed_if_it_cannot_be_written_down_first()
    {
        var spooler = new SimulatedSpooler(Name);
        await Assert.ThrowsAsync<InvalidOperationException>(() => new SpooledPrinter(spooler, Name, Short).PrintAsync([Receipt], false, _ => throw new InvalidOperationException("Full."), Cancel));
        Assert.Empty(spooler.Paper.Pieces);
    }

    [Fact]
    public async Task Someone_who_stops_waiting_leaves_nothing_in_the_queue()
    {
        var spooler = new SimulatedSpooler(Name) { StopsAfter = 0 };
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
        stop.CancelAfter(100);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new SpooledPrinter(spooler, Name, PrinterPatience.Usual).PrintAsync([Receipt], false, _ => Task.CompletedTask, stop.Token));
        Assert.Equal(0, spooler.Waiting);
    }

    private Task<PrintResult> PrintAsync(SimulatedSpooler spooler, bool opensDrawer = false) =>
        new SpooledPrinter(spooler, Name, Short).PrintAsync([Receipt], opensDrawer, _ => { _starts++; return Task.CompletedTask; }, Cancel);
}
