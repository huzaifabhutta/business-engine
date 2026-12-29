using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using App.Printing.Printers;

namespace App.Printing.Tests.Printers;

public sealed class NetworkPrinterTests
{
    private static readonly PrinterPatience Short = new(TimeSpan.FromSeconds(1), TimeSpan.FromMilliseconds(300), TimeSpan.FromMilliseconds(600));
    private static readonly DotImage Receipt = Draw();
    private int _starts;

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public async Task A_receipt_comes_out_once_and_whole_whatever_the_printer_can_say(bool answers, bool knowsWhenDone)
    {
        await using var printer = new SimulatedPrinter { Answers = answers, KnowsWhenDone = knowsWhenDone };
        Assert.Equal(new PrintResult(PrintOutcome.Printed, null), await PrintAsync(printer, opensDrawer: true));
        await Eventually(() => printer.Paper.Pieces.Count == 1);
        Assert.Equal(Receipt.ToPng(), printer.Paper.Pieces[0].ToPng());
        Assert.Equal((2, 1), (printer.Paper.DrawerPulses, _starts));
    }

    [Fact]
    public async Task A_printer_that_is_off_prints_nothing()
    {
        using var free = new TcpListener(IPAddress.Loopback, 0);
        free.Start();
        var port = ((IPEndPoint)free.LocalEndpoint).Port;
        free.Stop();
        Assert.Equal(new PrintResult(PrintOutcome.NotStarted, PrinterProblem.Off), await PrintAsync(port));
        Assert.Equal(0, _starts);
    }

    [Theory]
    [InlineData(PrinterProblem.NoPaper)]
    [InlineData(PrinterProblem.Open)]
    [InlineData(PrinterProblem.Broken)]
    public async Task A_printer_that_is_not_ready_gets_nothing_to_print(PrinterProblem problem)
    {
        await using var printer = new SimulatedPrinter
        {
            PaperLeft = problem == PrinterProblem.NoPaper ? 0 : int.MaxValue,
            IsOpen = problem == PrinterProblem.Open,
            IsBroken = problem == PrinterProblem.Broken,
        };
        Assert.Equal(new PrintResult(PrintOutcome.NotStarted, problem), await PrintAsync(printer));
        Assert.Equal((0, 0), (_starts, printer.Received));
    }

    [Fact]
    public async Task Paper_that_runs_out_halfway_is_noticed()
    {
        await using var printer = new SimulatedPrinter { PaperLeft = 20_000 };
        Assert.Equal(new PrintResult(PrintOutcome.MayHavePrinted, PrinterProblem.NoPaper), await PrintAsync(printer));
        Assert.Equal((1, 0), (_starts, printer.Paper.Pieces.Count));
    }

    [Theory]
    [InlineData(true, 10)]
    [InlineData(true, 20_000)]
    [InlineData(false, 20_000)]
    public async Task After_a_cut_cable_nobody_knows_what_is_on_the_paper(bool answers, int after)
    {
        await using var printer = new SimulatedPrinter { Answers = answers, CutsOffAfter = after };

        // A silent printer is only listened to for a moment, and a busy computer needs longer than a test usually allows.
        var patient = Short with { Answer = TimeSpan.FromSeconds(2) };
        Assert.Equal(
            new PrintResult(PrintOutcome.MayHavePrinted, PrinterProblem.Interrupted),
            await new NetworkPrinter("127.0.0.1", printer.Port, patient).PrintAsync([Receipt], false, StartAsync, Cancel));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Nobody_waits_longer_than_the_limit_for_a_printer_that_stops_listening(bool answers)
    {
        await using var printer = new SimulatedPrinter { Answers = answers, HangsAfter = 5_000 };
        var clock = Stopwatch.StartNew();
        var endless = new DotImage(576, new byte[72 * 60_000]);
        var result = await new NetworkPrinter("127.0.0.1", printer.Port, Short).PrintAsync([endless], false, StartAsync, Cancel);
        Assert.Equal(new PrintResult(PrintOutcome.MayHavePrinted, PrinterProblem.Interrupted), result);
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(4), $"It took {clock.Elapsed}.");
    }

    [Fact]
    public async Task Nothing_is_printed_if_it_cannot_be_written_down_first()
    {
        await using var printer = new SimulatedPrinter();
        await Assert.ThrowsAsync<InvalidOperationException>(() => new NetworkPrinter("127.0.0.1", printer.Port, Short)
            .PrintAsync([Receipt], true, _ => throw new InvalidOperationException("The disk is full."), Cancel));
        Assert.Equal((0, 0), (printer.Received, printer.Paper.DrawerPulses));
    }

    [Fact]
    public async Task Someone_who_stops_waiting_is_not_told_that_the_printer_failed()
    {
        await using var printer = new SimulatedPrinter { HangsAfter = 1 };
        using var stop = new CancellationTokenSource(200);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new NetworkPrinter("127.0.0.1", printer.Port, PrinterPatience.Usual)
            .PrintAsync([Receipt], false, StartAsync, stop.Token));
    }

    private static DotImage Draw()
    {
        var receipt = SampleReceipts.Sale("en");
        return ReceiptPicture.Draw(receipt, SampleReceipts.LookOf(receipt, PaperSize.Wide))[0];
    }

    private static async Task Eventually(Func<bool> isTrue)
    {
        for (var i = 0; i < 200 && !isTrue(); i++) await Task.Delay(10, Cancel);
        Assert.True(isTrue());
    }

    private Task<PrintResult> PrintAsync(SimulatedPrinter printer, bool opensDrawer = false) => PrintAsync(printer.Port, opensDrawer);

    private Task<PrintResult> PrintAsync(int port, bool opensDrawer = false) =>
        new NetworkPrinter("127.0.0.1", port, Short).PrintAsync([Receipt], opensDrawer, StartAsync, Cancel);

    private Task StartAsync(CancellationToken cancel)
    {
        _starts++;
        return Task.CompletedTask;
    }
}
