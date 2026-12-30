using App.Site.Tests;
using App.Site.Tests.Taxes;
using Engine.Contracts.Security;
using Engine.Contracts.Tax;

namespace App.Site.Live.Tests;

/// <summary>The program starts itself again when a site goes live. A class of its own, so that it runs beside the power cuts.</summary>
public sealed class RestartingLiveTests
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task If_the_files_cannot_be_moved_the_program_ends_and_the_site_is_live_once_they_can()
    {
        await using var service = await PunjabSimulator.StartAsync();
        await using var node = await InterruptedLiveTests.OpenAsync(service);
        var blocked = Path.Combine(node.Folder, "test");
        await node.RestartAsync(async () =>
        {
            await using (var site = await RunningSite.StartAsync(node.Options(), _ => { }, Cancel))
            {
                var ended = site.WaitForStopAsync();
                using var counter = await InterruptedLiveTests.SignInAsync(node, site.Node);
                await File.WriteAllTextAsync(blocked, "This is no folder.", Cancel);
                await counter.SendAsync(GoingLiveTests.Command);
                await Assert.ThrowsAnyAsync<IOException>(() => ended.WaitAsync(TimeSpan.FromSeconds(10), Cancel));
                Assert.True(site.HasFailed);
            }

            await Assert.ThrowsAnyAsync<IOException>(() => RunningSite.StartAsync(node.Options(), _ => { }, Cancel));
            File.Delete(blocked);
        });

        await node.Counter.SignInAsync(node.Staff[StaffRole.Owner], TestNode.OwnerPin);
        Assert.False((await node.Counter.AskAsync(new ReadTaxConnection())).IsTest);
    }

    [Fact]
    public async Task Whoever_waits_for_the_end_of_the_program_goes_on_waiting_when_the_site_goes_live()
    {
        await using var service = await PunjabSimulator.StartAsync();
        await using var node = await InterruptedLiveTests.OpenAsync(service);
        await node.RestartAsync(async () =>
        {
            Task<bool> ended;
            await using (var site = await RunningSite.StartAsync(node.Options(), _ => { }, Cancel))
            {
                (ended, var before) = (site.WaitForStopAsync(), site.Node);
                using var counter = await InterruptedLiveTests.SignInAsync(node, site.Node);
                await counter.SendAsync(GoingLiveTests.Command);
                for (var i = 0; ReferenceEquals(before, site.Node) && i < 500; i++) await Task.Delay(20, Cancel);
                Assert.NotSame(before, site.Node);
                Assert.False(ended.IsCompleted, "The service of Windows would end, although the site is live now.");
            }

            Assert.False(await ended.WaitAsync(TimeSpan.FromSeconds(10), Cancel));
        });
    }
}
