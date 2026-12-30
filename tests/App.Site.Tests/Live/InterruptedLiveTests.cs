using App.Site.Tests.Taxes;
using Engine.Contracts.Security;
using Engine.Contracts.Tax;

namespace App.Site.Tests.Live;

/// <summary>The power fails while a site goes live. Whatever was done until then, the next start is either still testing or completely live.</summary>
public sealed class InterruptedLiveTests
{
    /// <summary>What the program does with the files, in this order.</summary>
    private static readonly Action<string>[] Steps =
    [
        folder => Directory.CreateDirectory(Path.Combine(folder, "test")),
        folder => Directory.Move(Path.Combine(folder, "backups"), Path.Combine(folder, "test", "backups")),
        folder => Move(folder, "node-id"),
        folder => Move(folder, "site.db-wal"),
        folder => Move(folder, "site.db-shm"),
        folder => Move(folder, "site.db"),
        folder => File.Move(Path.Combine(folder, "site.db.real"), Path.Combine(folder, "site.db")),
        folder => File.WriteAllText(Path.Combine(folder, "node-id.new"), "not comp"),
        folder => File.Copy(Path.Combine(folder, "going-live"), Path.Combine(folder, "node-id")),
        folder => File.Delete(Path.Combine(folder, "going-live")),
    ];

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public static TheoryData<int> EveryStep => [.. Enumerable.Range(0, Steps.Length + 1)];

    [Theory]
    [MemberData(nameof(EveryStep))]
    public async Task After_a_power_cut_at_any_step_the_next_start_is_completely_live(int done)
    {
        await using var service = await PunjabSimulator.StartAsync();
        await using var node = await OpenAsync(service);
        var tested = await File.ReadAllTextAsync(Path.Combine(node.Folder, "node-id"), Cancel);
        var real = string.Empty;
        await node.RestartAsync(async () =>
        {
            await GoLiveAndStopAsync(node);
            real = await File.ReadAllTextAsync(Path.Combine(node.Folder, "going-live"), Cancel);

            // As if the program had not been able to close the database.
            foreach (var end in new[] { "-wal", "-shm" }) await File.WriteAllBytesAsync(Path.Combine(node.Folder, $"site.db{end}"), [], Cancel);
            foreach (var step in Steps.Take(done)) step(node.Folder);
        });

        await node.Counter.SignInAsync(node.Staff[StaffRole.Owner], TestNode.OwnerPin);
        Assert.False((await node.Counter.AskAsync(new ReadTaxConnection())).IsTest);
        Assert.Equal("0", await node.ReadTextAsync("SELECT CAST(COUNT(*) AS TEXT) FROM documents"));
        Assert.Equal("1", await node.ReadTextAsync("SELECT CAST(COUNT(*) AS TEXT) FROM documents", "test/site.db"));
        Assert.Equal((real, tested), (await File.ReadAllTextAsync(Path.Combine(node.Folder, "node-id"), Cancel), await File.ReadAllTextAsync(Path.Combine(node.Folder, "test", "node-id"), Cancel)));
        Assert.True(File.Exists(Path.Combine(node.Folder, "test", "backups", "practised")));
        Assert.False(File.Exists(Path.Combine(node.Folder, "going-live")));
        Assert.False(File.Exists(Path.Combine(node.Folder, "site.db.real")));
        await GoingLiveTests.SellAsync(node);
        Assert.Equal("1", await node.ReadTextAsync("SELECT CAST(COUNT(*) AS TEXT) FROM documents WHERE is_test_mode = 0"));
    }

    [Fact]
    public async Task After_a_power_cut_while_the_real_database_is_made_the_site_goes_on_testing_and_can_go_live_later()
    {
        await using var service = await PunjabSimulator.StartAsync();
        await using var node = await OpenAsync(service);
        await node.RestartAsync(() => File.WriteAllTextAsync(Path.Combine(node.Folder, "site.db.real"), "only half of it", Cancel));

        Assert.True((await node.Counter.AskAsync(new ReadTaxConnection())).IsTest);
        Assert.Equal("1", await node.ReadTextAsync("SELECT CAST(COUNT(*) AS TEXT) FROM documents"));
        await GoingLiveTests.GoLiveAsync(node);
        Assert.Equal("0", await node.ReadTextAsync("SELECT CAST(COUNT(*) AS TEXT) FROM documents"));
    }

    [Fact]
    public async Task If_the_files_cannot_be_moved_the_program_ends_and_the_site_is_live_once_they_can()
    {
        await using var service = await PunjabSimulator.StartAsync();
        await using var node = await OpenAsync(service);
        var blocked = Path.Combine(node.Folder, "test");
        await node.RestartAsync(async () =>
        {
            await using (var site = await RunningSite.StartAsync(node.Options(), _ => { }, Cancel))
            {
                var ended = site.WaitForStopAsync();
                using var counter = await SignInAsync(node, site.Node);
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
        await using var node = await OpenAsync(service);
        await node.RestartAsync(async () =>
        {
            Task<bool> ended;
            await using (var site = await RunningSite.StartAsync(node.Options(), _ => { }, Cancel))
            {
                (ended, var before) = (site.WaitForStopAsync(), site.Node);
                using var counter = await SignInAsync(node, site.Node);
                await counter.SendAsync(GoingLiveTests.Command);
                for (var i = 0; ReferenceEquals(before, site.Node) && i < 500; i++) await Task.Delay(20, Cancel);
                Assert.NotSame(before, site.Node);
                Assert.False(ended.IsCompleted, "The service of Windows would end, although the site is live now.");
            }

            Assert.False(await ended.WaitAsync(TimeSpan.FromSeconds(10), Cancel));
        });
    }

    private static async Task<TestNode> OpenAsync(PunjabSimulator service)
    {
        var node = await GoingLiveTests.OpenAsync(service);
        await GoingLiveTests.SellAsync(node);
        await GoingLiveTests.CloseAsync(node);
        Directory.CreateDirectory(Path.Combine(node.Folder, "backups"));
        await File.WriteAllTextAsync(Path.Combine(node.Folder, "backups", "practised"), string.Empty, Cancel);
        return node;
    }

    /// <summary>The program ends right after the owner's wish, before it could start again.</summary>
    private static async Task GoLiveAndStopAsync(TestNode node)
    {
        await using var site = await SiteNode.StartAsync(node.Options(), Cancel);
        using var counter = await SignInAsync(node, site);
        await counter.SendAsync(GoingLiveTests.Command);
        Assert.True(site.LiveReady.IsCompleted);
    }

    private static async Task<Screen> SignInAsync(TestNode node, SiteNode site)
    {
        var counter = new Screen(site.Address, node.Business, node.Site) { Device = node.Counter.Device, Key = node.Counter.Key };
        await counter.SignInAsync(node.Staff[StaffRole.Owner], TestNode.OwnerPin);
        return counter;
    }

    private static void Move(string folder, string file) => File.Move(Path.Combine(folder, file), Path.Combine(folder, "test", file));
}
