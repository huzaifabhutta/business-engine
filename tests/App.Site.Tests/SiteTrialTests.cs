using System.Net;
using System.Net.Sockets;
using App.Site.Backups;
using App.Site.Printing;
using App.Site.Sharing;
using App.Site.Tests.Printing;
using Engine.Contracts.Items;
using Engine.Storage.Tests;

namespace App.Site.Tests;

/// <summary>The first start of a new version, before anybody relies on it.</summary>
public sealed class SiteTrialTests
{
    [Fact]
    public async Task Nothing_outside_of_the_computer_notices_the_trial()
    {
        // A job waits for a printer that is switched off, other devices may connect, and no backup was made yet.
        int port;
        using (var free = new TcpListener(IPAddress.Loopback, 0))
        {
            free.Start();
            port = ((IPEndPoint)free.LocalEndpoint).Port;
        }

        using var printer = new TcpListener(IPAddress.Loopback, port);
        await using var node = await PrintingNode.OpenAsync();
        await node.Counter.SendAsync(new SavePrinters([PrintingNode.Printer("Kitchen", port)], [new DestinationChoice("kitchen", "Kitchen")], []));
        await node.OrderAsync("kitchen", "Table 4");
        await node.Counter.SendAsync(new ShareOverNetwork(true));
        await node.RestartAsync(async () =>
        {
            printer.Start();
            var options = node.Options() with { Cloud = new Uri($"http://127.0.0.1:{port}"), ReadNetworks = () => ["[::1]"], BackupTimes = new BackupTimes { Pause = TimeSpan.FromMilliseconds(10) } };
            await using (var trial = await SiteNode.StartAsync(SiteTrial.Isolate(options), TestContext.Current.CancellationToken))
            {
                await Task.Delay(700, TestContext.Current.CancellationToken);
                Assert.Null(trial.AddressForOthers);
            }

            Assert.False(printer.Pending());
            Assert.Empty(Directory.Exists(Path.Combine(node.Folder, "backups")) ? Directory.GetFiles(Path.Combine(node.Folder, "backups")) : []);
        });

        // Afterwards the job is still there and gets its paper.
        using var paper = await printer.AcceptTcpClientAsync(TestContext.Current.CancellationToken).AsTask().WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.True(paper.Connected);
    }

    [Fact]
    public async Task A_version_that_works_ends_well_and_the_records_are_still_there()
    {
        await using var node = await TestNode.OpenAsync();
        await node.RestartAsync(async () => Assert.Equal(0, await SiteProgram.RunAsync(node.Options() with { IsTrial = true })));
        Assert.Contains(await node.Counter.AskAsync(new ListItems()), i => i.ItemId == node.Tea.ItemId);
    }

    [Fact]
    public async Task A_version_that_cannot_read_the_records_says_so()
    {
        await using var node = await TestNode.OpenAsync();
        await node.Node.DisposeAsync();
        await DamagedFile.MakeAsync(Path.Combine(node.Folder, "site.db"));
        Assert.Equal(1, await SiteProgram.RunAsync(node.Options() with { IsTrial = true }));
    }

    [Fact]
    public async Task While_the_program_still_runs_no_trial_begins()
    {
        await using var node = await TestNode.OpenAsync();
        Assert.Equal(1, await SiteProgram.RunAsync(node.Options() with { IsTrial = true }));
    }
}
