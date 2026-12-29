using App.Site.Recovery;
using Engine.Runtime.Recovery;
using Engine.Storage.Tests;

namespace App.Site.Tests.Recovery;

public sealed class SiteRecoveryTests
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Folders_that_cannot_be_right_are_refused_and_nothing_changes()
    {
        await using var node = await TestNode.OpenAsync();
        await using var stranger = await TestNode.OpenAsync();
        await stranger.Node.DisposeAsync();
        Assert.Contains("cannot be used", await RefusalAsync(node, stranger.Folder), StringComparison.Ordinal);
        await node.Node.DisposeAsync();
        const string Commands = "SELECT CAST(COUNT(*) AS TEXT) FROM commands";
        var before = await node.ReadTextAsync(Commands);

        Assert.Contains("another site", await RefusalAsync(node, stranger.Folder), StringComparison.Ordinal);
        Assert.Contains("no site.db", await RefusalAsync(node, Path.Combine(node.Folder, "logs")), StringComparison.Ordinal);
        Assert.Contains("never sent", await RefusalAsync(node, node.Folder), StringComparison.Ordinal);
        await node.DamageAsync("INSERT INTO sync_state (business_id, site_id, confirmed_number, difference_count) SELECT business_id, site_id, 0, 0 FROM site_settings");
        Assert.Contains("this computer itself", await RefusalAsync(node, node.Folder), StringComparison.Ordinal);
        await DamagedFile.MakeAsync(Path.Combine(stranger.Folder, "site.db"));
        Assert.Contains("old database is damaged", await RefusalAsync(node, stranger.Folder), StringComparison.Ordinal);

        Assert.False(File.Exists(Path.Combine(node.Folder, "site.db.next")));
        Assert.Equal(before, await node.ReadTextAsync(Commands));
        await using var empty = await TestNode.StartAsync();
        await empty.Node.DisposeAsync();
        File.Delete(Path.Combine(empty.Folder, "site.db"));
        Assert.Contains("no records", await RefusalAsync(empty, node.Folder), StringComparison.Ordinal);
    }

    [Fact]
    public void The_person_hears_everything_that_somebody_has_to_look_at()
    {
        var quiet = RecoveryWords.Describe(new RecoveredSite(new RecoveredRecords(0, 0, [], 0, 0), 0));
        Assert.StartsWith("No sale was missing.", quiet, StringComparison.Ordinal);
        Assert.Equal(2, quiet.Split('\n').Length);

        var all = RecoveryWords.Describe(new RecoveredSite(new RecoveredRecords(12, 3, ["LHR-1-000007"], 1, 2), 4));
        foreach (var part in new[] { "12 sales", "3 of them belong to days that are already closed", "twice: LHR-1-000007", "1 days were closed", "2 open orders", "4 changes of the menu" })
            Assert.Contains(part, all, StringComparison.Ordinal);
        Assert.Equal("D:\\Old", SiteNodeOptions.Read(["--recover", "D:\\Old"])!.RecoverySource);
    }

    private static async Task<string> RefusalAsync(TestNode node, string source) =>
        (await Assert.ThrowsAsync<IOException>(() => SiteRecovery.RunAsync(node.Options(), source, () => null, Cancel))).Message;
}
