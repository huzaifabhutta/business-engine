using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using App.Printing.Tests.Printers;
using App.Site.Tests;

namespace App.Site.Printing.Tests;

public sealed class PrinterSearchTests
{
    private const string Usb = "EPSON TM-T20III Receipt";

    [Fact]
    public async Task Printers_of_the_computer_and_of_the_network_are_found_without_those_that_are_connected()
    {
        var tried = new ConcurrentBag<string>();
        await using var node = await OpenAsync(["192.168.1.20", "192.168.1.21"], tried, "192.168.1.9", "192.168.1.50", "192.168.1.60", "192.168.1.20");
        Assert.Equal(
            [new($"local:{Usb}", Usb), new("192.168.1.9", null), new("192.168.1.50", null), new FoundPrinter("192.168.1.60", null)],
            await node.Counter.AskAsync(new FindPrinters()));

        // The computer itself is no printer, and nobody is asked twice.
        Assert.Equal(252, tried.Count);
        Assert.Equal(252, tried.Distinct().Count());

        // One that is connected already may be printing, so it is not even tried.
        await node.Counter.SendAsync(new SavePrinters([new("Till", $"local:{Usb}", "80mm"), new("Kitchen", "192.168.1.50:9100", "80mm")], [], []));
        tried.Clear();
        Assert.Equal([new("192.168.1.9", null), new FoundPrinter("192.168.1.60", null)], await node.Counter.AskAsync(new FindPrinters()));
        Assert.DoesNotContain("192.168.1.50", tried);
    }

    [Fact]
    public async Task Only_networks_of_the_building_are_searched_and_not_more_than_three_of_them()
    {
        var tried = new ConcurrentBag<string>();
        await using var node = await OpenAsync(["203.0.113.7", "[::1]", "10.1.2.3", "172.16.0.5", "192.168.8.4", "192.168.9.4"], tried);
        await node.Counter.AskAsync(new FindPrinters());
        Assert.Equal(["10.1.2", "172.16.0", "192.168.8"], tried.Select(a => a[..a.LastIndexOf('.')]).Distinct().Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Staff_cannot_search_and_a_computer_without_a_network_finds_nothing()
    {
        await using var node = await OpenAsync([], []);
        var tablet = await node.AddTabletAsync();
        Assert.Equal("permission.missing", (await tablet.RefusalAsync(new FindPrinters())).Code);
        Assert.Equal([new FoundPrinter($"local:{Usb}", Usb)], await node.Counter.AskAsync(new FindPrinters()));
    }

    [Fact]
    public async Task Something_that_listens_is_found_without_a_word_and_silence_ends_soon()
    {
        await using var printer = new SimulatedPrinter();
        Assert.True(await PrinterSearch.AnswersAsync(new IPEndPoint(IPAddress.Loopback, printer.Port), TestContext.Current.CancellationToken));
        Assert.Equal((0, 0), (printer.Received, printer.Paper.Pieces.Count));
        await printer.DisposeAsync();
        var started = Stopwatch.GetTimestamp();
        Assert.False(await PrinterSearch.AnswersAsync(new IPEndPoint(IPAddress.Loopback, printer.Port), TestContext.Current.CancellationToken));
        Assert.InRange(Stopwatch.GetElapsedTime(started), TimeSpan.Zero, TimeSpan.FromSeconds(4));
    }

    [Fact]
    public async Task Not_more_than_a_part_of_the_network_is_asked_at_the_same_time()
    {
        var (now, most) = (0, 0);
        await using var node = await PrintingNode.OpenAsync();
        node.Change = options => options with
        {
            ReadNetworks = () => ["192.168.1.20"],
            TryPrinter = async (_, cancel) =>
            {
                var count = Interlocked.Increment(ref now);
                InterlockedMax(ref most, count);
                await Task.Delay(20, cancel);
                Interlocked.Decrement(ref now);
                return false;
            },
        };
        await node.RestartAsync();
        Assert.Empty(await node.Counter.AskAsync(new FindPrinters()));
        Assert.InRange(most, 2, 128);
    }

    private static void InterlockedMax(ref int most, int value)
    {
        for (var seen = Volatile.Read(ref most); value > seen; seen = Volatile.Read(ref most))
            if (Interlocked.CompareExchange(ref most, value, seen) == seen) return;
    }

    private static async Task<TestNode> OpenAsync(string[] own, ConcurrentBag<string> tried, params string[] answering)
    {
        var node = await PrintingNode.OpenAsync();
        node.Change = options => options with
        {
            Spooler = new SimulatedSpooler(Usb),
            ReadNetworks = () => own,
            TryPrinter = (address, _) =>
            {
                tried.Add($"{address}");
                return Task.FromResult(answering.Contains($"{address}"));
            },
        };
        await node.RestartAsync();
        return node;
    }
}
