using App.Site;
using Engine.Contracts.Security;
using Engine.Storage.Sync;
using Engine.Storage.Tests;
using Engine.Storage.Tests.Sync;

namespace App.Cloud.Tests.Recovery;

/// <summary>A new computer that does not get everything at once, or that has no right to it.</summary>
public sealed class BrokenReplacementTests(PostgresServer server) : ReplacementWork(server)
{
    [Fact]
    public async Task What_was_interrupted_goes_on_where_it_was_without_asking_for_the_code_again()
    {
        await using var pair = await SyncPair.OpenAsync(Server);
        await MixedWork.DoAsync(pair.Till);
        await pair.SendAllAsync();
        await using var cloud = await CloudNode.StartAsync(SyncSenderTests.Options(pair), Cancel);
        var code = await CloudNode.ReplaceAsync(SyncSenderTests.Options(pair), pair.Sender.BusinessId, pair.Sender.SiteId, Cancel);
        var options = Options(pair, cloud);

        var dead = new BreakingLine(new Random(1)) { IsCut = request => request > 12 };
        var problem = await Assert.ThrowsAsync<IOException>(() => Replacement(options, code, dead).RunAsync(Cancel));
        Assert.Contains("goes on where it was", problem.Message, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(Folder, "site.db")));
        if (!OperatingSystem.IsWindows())
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(Path.Combine(Folder, "replacement")));

        var good = new BreakingLine(new Random(1)) { IsCut = _ => false };
        await Replacement(options, null, good).RunAsync(Cancel);
        Assert.Contains(good.Asked, a => a.Contains("table=items&after=", StringComparison.Ordinal));
        Assert.Equal(["cloud-key", "in-use", "node-id", "site.db"], Directory.GetFiles(Folder).Select(Path.GetFileName).Order());

        // Someone who types it once more does not lose what is there.
        Assert.Contains("already records", (await Assert.ThrowsAsync<IOException>(() => Replacement(options, code).RunAsync(Cancel))).Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_computer_that_stopped_while_the_files_were_moved_does_not_start_and_can_do_it_again()
    {
        await using var pair = await SyncPair.OpenAsync(Server);
        await pair.SendAllAsync();
        await using var cloud = await CloudNode.StartAsync(SyncSenderTests.Options(pair), Cancel);
        var code = await CloudNode.ReplaceAsync(SyncSenderTests.Options(pair), pair.Sender.BusinessId, pair.Sender.SiteId, Cancel);
        var options = Options(pair, cloud);
        await Replacement(options, code).RunAsync(Cancel);
        var node = await File.ReadAllTextAsync(Path.Combine(Folder, "node-id"), Cancel);
        await File.WriteAllTextAsync(Path.Combine(Folder, "being-replaced"), string.Empty, Cancel);
        await File.WriteAllTextAsync(Path.Combine(Folder, "replacement"), $"{code.Text.Reveal()}\n{node}", Cancel);
        File.Copy(Path.Combine(Folder, "site.db"), Path.Combine(Folder, "site.db.download"));

        Assert.Contains("do the same again", (await Assert.ThrowsAsync<IOException>(() => SiteNode.StartAsync(options, Cancel))).Message, StringComparison.Ordinal);
        await Replacement(options, null).RunAsync(Cancel);
        await using var started = await SiteNode.StartAsync(options, Cancel);
        Assert.Null(started.Damage);
    }

    [Fact]
    public async Task Records_that_changed_on_the_way_are_never_used()
    {
        await using var pair = await SyncPair.OpenAsync(Server);
        await MixedWork.DoAsync(pair.Till);
        await pair.SendAllAsync();
        await using var cloud = await CloudNode.StartAsync(SyncSenderTests.Options(pair), Cancel);
        var code = await CloudNode.ReplaceAsync(SyncSenderTests.Options(pair), pair.Sender.BusinessId, pair.Sender.SiteId, Cancel);
        var liar = new BreakingLine(new Random(1)) { IsCut = _ => false, Change = "stock_entries" };
        var problem = await Assert.ThrowsAsync<IOException>(() => Replacement(Options(pair, cloud), code, liar).RunAsync(Cancel));
        Assert.Contains("stock_entries has", problem.Message, StringComparison.Ordinal);
        Assert.Empty(Directory.GetFiles(Folder, "site.db*"));

        // The code still works for the same computer.
        await Replacement(Options(pair, cloud), null).RunAsync(Cancel);
    }

    [Fact]
    public async Task A_code_that_does_not_work_is_forgotten_so_that_the_next_one_can_be_typed()
    {
        await using var pair = await SyncPair.OpenAsync(Server);
        await pair.SendAllAsync();
        await using var cloud = await CloudNode.StartAsync(SyncSenderTests.Options(pair), Cancel);
        var options = Options(pair, cloud);
        Assert.Contains("not a code", (await Assert.ThrowsAsync<IOException>(() => Replacement(options, null, text: "1.2.3").RunAsync(Cancel))).Message, StringComparison.Ordinal);

        var first = await CloudNode.ReplaceAsync(SyncSenderTests.Options(pair), pair.Sender.BusinessId, pair.Sender.SiteId, Cancel);
        var second = await CloudNode.ReplaceAsync(SyncSenderTests.Options(pair), pair.Sender.BusinessId, pair.Sender.SiteId, Cancel);
        Assert.Contains("Ask support for a new code", (await Assert.ThrowsAsync<IOException>(() => Replacement(options, first).RunAsync(Cancel))).Message, StringComparison.Ordinal);
        await Replacement(options, second).RunAsync(Cancel);
    }

    [Fact]
    public async Task A_site_whose_records_never_all_arrived_cannot_be_continued_from_the_cloud()
    {
        await using var pair = await SyncPair.OpenAsync(Server);
        Task<string> RefusalAsync() => CodeAsync(() => CloudNode.ReplaceAsync(SyncSenderTests.Options(pair), pair.Sender.BusinessId, pair.Sender.SiteId, Cancel));
        Assert.Equal("sync.copy-unfinished", await RefusalAsync());
        var batch = (await pair.Outbox.ReadNextAsync(Cancel))!;
        await pair.ReceiveAsync(batch with { IsComplete = false });
        Assert.Equal("sync.copy-unfinished", await RefusalAsync());
        Assert.Equal("sync.unknown-site", await CodeAsync(() => CloudNode.ReplaceAsync(SyncSenderTests.Options(pair), pair.Sender.BusinessId, Guid.NewGuid(), Cancel)));

        // The old computer goes on as before.
        Assert.Equal(batch.Last, (await pair.ReceiveAsync(batch)).LastNumber);
    }

    [Fact]
    public async Task Only_the_computer_with_the_key_gets_records_and_only_those_of_its_site()
    {
        await using var pair = await SyncPair.OpenAsync(Server);
        await pair.SendAllAsync();
        var copy = new CloudCopy(pair.CloudDatabase, pair.Till.Site.Modules.Structures);
        await SyncSenderTests.SellAsync(pair);
        await pair.SendAllAsync();
        var sale = Assert.Single((await copy.ReadAsync(pair.Sender, "documents", null, Cancel)).Rows);
        Assert.Empty((await copy.ReadAsync(pair.Sender, "documents", sale, Cancel)).Rows);
        var lines = await copy.ReadAsync(pair.Sender, "document_lines", null, Cancel);
        Assert.Equal(lines.Rows.Skip(1), (await copy.ReadAsync(pair.Sender, "document_lines", lines.Rows[0], Cancel)).Rows);
        foreach (var wrong in new[] { "", "null", "{}", "[1]", """{"document_id":"1"}""" })
            Assert.Equal("request.invalid", await CodeAsync(() => copy.ReadAsync(pair.Sender, "documents", wrong, Cancel)));

        var other = pair.Sender with { SiteId = Guid.NewGuid() };
        await pair.Inbox.AllowAsync(other.BusinessId, other.SiteId, other.Key, Cancel);
        Assert.Empty((await copy.ReadAsync(other, "documents", null, Cancel)).Rows);
        Assert.Empty((await copy.ReadAsync(other, "document_lines", null, Cancel)).Rows);
        Assert.Equal("sync.unknown-site", await CodeAsync(() => copy.ReadAsync(pair.Sender with { Key = new SecretText("x") }, "documents", null, Cancel)));
        foreach (var secret in new[] { "staff_pins", "online_accounts", "sync_sites", "documents; DROP TABLE documents" })
            Assert.Equal("sync.cloud-too-old", await CodeAsync(() => copy.ReadAsync(pair.Sender, secret, null, Cancel)));
    }
}
