using System.Diagnostics;
using App.Printing.Tests.Printers;
using App.Site.Live.Tests;
using App.Site.Practice;
using App.Site.Printing;
using App.Site.Tests;
using App.Site.Tests.Taxes;
using Engine.Contracts.Jobs;
using Engine.Contracts.Receipts;

namespace App.Site.Sandbox.Tests;

/// <summary>The sandbox is a program of its own. Whatever happens to it, real sales go on.</summary>
public sealed class SandboxProgramTests
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_sandbox_that_crashes_stops_no_sale_and_is_there_again_with_what_was_tried_out()
    {
        await using var service = await PunjabSimulator.StartAsync();
        await using var node = await TestDatabaseTests.LiveAsync(service);
        using var practice = await TestDatabaseTests.OpenAsync(node);
        await TestDatabaseTests.SellAsync(node, practice);
        var first = node.Node.Test!.ProcessId!.Value;
        Assert.NotEqual(Environment.ProcessId, first);
        using (var crashed = Process.GetProcessById(first)) crashed.Kill();

        await LiveSite.SellAsync(node);
        await WaitForAnotherAsync(node, first);
        Assert.Equal("1", await node.ReadTextAsync("SELECT CAST(COUNT(*) AS TEXT) FROM documents", "test/site.db"));
    }

    [Fact]
    public async Task A_sandbox_that_hangs_stops_no_sale_and_another_one_takes_its_place()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Only Unix can make a program hang from outside.");
        await using var service = await PunjabSimulator.StartAsync();
        await using var node = await TestDatabaseTests.LiveAsync(service, look: TimeSpan.FromMilliseconds(500));

        // Nobody signs in there. With so little patience, a busy computer can replace it before it hangs.
        await node.Counter.SendAsync(new OpenTestDatabase(true));
        await TestDatabaseTests.WaitAsync(node, TestDatabaseState.Open);
        var first = node.Node.Test!.ProcessId!.Value;
        using (var stop = Process.Start("kill", ["-STOP", $"{first}"])) await stop.WaitForExitAsync(Cancel);
        await LiveSite.SellAsync(node);
        await WaitForAnotherAsync(node, first);
    }

    [Fact]
    public async Task The_computer_serves_the_sandbox_last_and_it_ends_together_with_the_real_program()
    {
        await using var service = await PunjabSimulator.StartAsync();
        var node = await TestDatabaseTests.LiveAsync(service);
        await using var closing = node;
        using (await TestDatabaseTests.OpenAsync(node))
        {
            using var sandbox = Process.GetProcessById(node.Node.Test!.ProcessId!.Value);
            Assert.Equal(ProcessPriorityClass.BelowNormal, sandbox.PriorityClass);
            await node.Node.DisposeAsync();
            Assert.True(sandbox.HasExited);
        }
    }

    [Fact]
    public async Task Before_it_is_turned_off_every_device_in_it_hears_of_it()
    {
        await using var service = await PunjabSimulator.StartAsync();
        await using var node = await TestDatabaseTests.LiveAsync(service, notice: TimeSpan.FromSeconds(2));
        using var practice = await TestDatabaseTests.OpenAsync(node);
        var address = new Uri((await node.Counter.AskAsync(new ReadTestDatabase())).Address!);
        await using var screen = await practice.ListenAsync();
        Assert.Equal("start", (await screen.NextAsync())!.Value.Kind);
        await node.Counter.SendAsync(new OpenTestDatabase(false));
        Assert.Equal("closing", (await screen.NextAsync())!.Value.Kind);
        using var http = new HttpClient();
        Assert.Contains("\"isClosing\":true", await http.GetStringAsync(new Uri(address, "/screens/start.json"), Cancel), StringComparison.Ordinal);
        await TestDatabaseTests.WaitAsync(node, TestDatabaseState.Closed);
    }

    [Fact]
    public async Task Nothing_is_printed_until_a_manager_allows_it_and_then_each_order_says_that_it_is_a_test_and_no_drawer_opens()
    {
        await using var service = await PunjabSimulator.StartAsync();
        await using var node = await TestDatabaseTests.LiveAsync(service);
        await using var printer = new SimulatedPrinter();
        await node.Counter.SendAsync(new SavePrinters([new("K", $"127.0.0.1:{printer.Port}", "80mm")], [new("Kitchen", "K")], [new(node.Counter.Device, "K", HasDrawer: true)]));
        using var practice = await TestDatabaseTests.OpenAsync(node);
        Assert.Equal("printer.sandbox", (await practice.RefusalAsync(new SavePrinters([], [], []))).Code);
        Assert.False((await node.Counter.AskAsync(new ReadTestDatabase())).Prints);
        await practice.SendAsync(new QueueJob("Kitchen", "Table 1", [new JobLine(1, "Tea", null)]));
        await Task.Delay(TimeSpan.FromSeconds(1), Cancel);
        Assert.Empty(printer.Paper.Pieces);

        await node.Counter.SendAsync(new OpenTestDatabase(true, Prints: true));
        Assert.True((await node.Counter.AskAsync(new ReadTestDatabase())).Prints);
        for (var i = 0; (await practice.AskAsync(new ReadPrinters())).Printers.Count == 0; i++)
        {
            Assert.True(i < 250, "The sandbox did not hear of it.");
            await Task.Delay(20, Cancel);
        }

        // What was ordered before is left alone. The same sale would open the drawer of the real one.
        await practice.SendAsync(new QueueJob("Kitchen", "Table 2", [new JobLine(1, "Tea", null)]));
        var sale = await TestDatabaseTests.SellAsync(node, practice);
        await practice.SendAsync(new IssueReceipt(sale.SaleId, ReceiptMedium.Paper));
        for (var i = 0; printer.Paper.Pieces.Count < 2; i++)
        {
            Assert.True(i < 250, "Nothing came out.");
            await Task.Delay(20, Cancel);
        }

        await Task.Delay(TimeSpan.FromMilliseconds(500), Cancel);
        Assert.Equal((2, 0), (printer.Paper.Pieces.Count, printer.Paper.DrawerPulses));
        var job = (await practice.AskAsync(new ListWaitingJobs("Kitchen"))).Select(j => j.Content.Title);
        Assert.Equal(["Table 1"], job);

        // Turned on again, it prints nothing at first.
        await node.Counter.SendAsync(new OpenTestDatabase(false));
        await TestDatabaseTests.WaitAsync(node, TestDatabaseState.Closed);
        using var again = await TestDatabaseTests.OpenAsync(node);
        Assert.Empty((await again.AskAsync(new ReadPrinters())).Printers);
    }

    private static async Task WaitForAnotherAsync(TestNode node, int first)
    {
        for (var i = 0; (node.Node.Test!.ProcessId ?? first) == first || (await node.Counter.AskAsync(new ReadTestDatabase())).State != TestDatabaseState.Open; i++)
        {
            Assert.True(i < 1000, node.ReadLogs());
            await Task.Delay(20, Cancel);
        }
    }
}
