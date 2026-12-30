using App.Site;
using App.Site.Recovery;
using Engine.Contracts.Cash;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Storage;
using Engine.Storage.Backups;
using Engine.Storage.Tests;
using Engine.Storage.Tests.Sales;
using Engine.Storage.Tests.Sync;

namespace App.Cloud.Tests.Recovery;

/// <summary>A new computer takes the place of a broken one.</summary>
public sealed class SiteReplacementTests(PostgresServer server) : ReplacementWork(server)
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_new_computer_gets_every_record_over_a_breaking_connection_and_sells_on(bool isManagedInCloud)
    {
        await using var pair = await SyncPair.OpenAsync(Server);
        await pair.Till.Site.BecomeLiveAsync(Sample.Submission with { Mode = Engine.Core.Taxes.OperatingMode.Live, Registrations = new Dictionary<string, string> { ["1"] = "700001" } });
        await MixedWork.DineAsync(pair.Till);
        await MixedWork.InvoiceAsync(pair.Till);
        await MixedWork.DoAsync(pair.Till);
        await pair.SendAllAsync();
        if (isManagedInCloud) await ManageAsync(pair);
        var old = await ReadRowsAsync(Path.Combine(pair.Till.Site.Raw.Folder, "site.db"), pair);
        await using var cloud = await CloudNode.StartAsync(SyncSenderTests.Options(pair), Cancel);
        var code = await CloudNode.ReplaceAsync(SyncSenderTests.Options(pair), pair.Sender.BusinessId, pair.Sender.SiteId, Cancel);
        pair.Till.Site.Time.Now += TimeSpan.FromDays(1);

        var line = new BreakingLine(new Random(19));
        var options = Options(pair, cloud);
        var replaced = await Replacement(options, code, line).RunAsync(Cancel);
        Assert.InRange(line.Cuts, 5, 200);
        Assert.Equal(pair.Till.Site.Time.Now.AddDays(-1), replaced.RecordsUntil);

        // Every row is the same, except the counter that got a new key.
        var now = await ReadRowsAsync(Path.Combine(Folder, "site.db"), pair);
        foreach (var (table, rows) in old.Where(t => t.Key != "devices" && !(isManagedInCloud && t.Key is "site_settings" or "items")))
        {
            Assert.NotEmpty(rows);
            Assert.True(rows.IsSubsetOf(now[table]), $"{table}: {rows.Except(now[table]).FirstOrDefault()} is missing.");
        }

        // What was recorded in the cloud stays there, and the site knows from the first moment who manages its settings.
        Assert.DoesNotContain(now["audit_entries"], r => r.Contains($"{CloudNode.NodeId}", StringComparison.OrdinalIgnoreCase));
        var version = isManagedInCloud ? await pair.Cloud.ReadAsync<long>("SELECT version FROM settings_versions") : 0;
        Assert.Equal(version, await new RawDatabaseFile(Folder).ReadAsync("SELECT settings_version FROM sync_state"));

        await using var node = await SiteNode.StartAsync(options, Cancel);
        using var counter = await SignInAsync(node, pair, replaced.Access);
        var day = await counter.AskAsync(new ReadOpenDay());
        Assert.Equal("1", replaced.Access.StationCode);
        var sale = pair.Till.Example(Till.Pay(PaymentMethod.Cash, 2_204));
        var sold = await counter.SendAsync(new CompleteSale(sale));
        Assert.Matches("^LHR-1-[0-9A-Z]{5}-000001$", sold.InvoiceNumber);
        Assert.Equal(DateOnly.FromDateTime(pair.Till.Site.Time.Now.UtcDateTime), day.BusinessDate);
        await WaitAsync(pair, $"SELECT COUNT(*) FROM documents WHERE document_id = '{sale.SaleId}'");
        await WaitAsync(pair, "SELECT COUNT(*) FROM events WHERE type = 'site.continued'");
        Assert.Equal(0, await pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM (SELECT document_id FROM documents GROUP BY 1 HAVING COUNT(*) > 1) d"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task What_the_old_computer_had_not_sent_reaches_the_new_one_and_the_cloud_once(bool fromBackup)
    {
        await using var pair = await SyncPair.OpenAsync(Server);
        await pair.Till.Site.BecomeLiveAsync(Sample.Submission with { Mode = Engine.Core.Taxes.OperatingMode.Live, Registrations = new Dictionary<string, string> { ["1"] = "700001" } });
        await MixedWork.DineAsync(pair.Till);
        await pair.SendAllAsync();
        await SyncSenderTests.SellAsync(pair);
        await SyncSenderTests.SellAsync(pair);
        await using var cloud = await CloudNode.StartAsync(SyncSenderTests.Options(pair), Cancel);
        var code = await CloudNode.ReplaceAsync(SyncSenderTests.Options(pair), pair.Sender.BusinessId, pair.Sender.SiteId, Cancel);
        var options = Options(pair, cloud);
        await Replacement(options, code).RunAsync(Cancel);

        // The disk of the old computer, with sales that are only in the second file of its database, or its last backup.
        var old = pair.Till.Site.Raw.Folder;
        var key = RecoveryKey.Create(new SystemSecretSource());
        if (fromBackup)
        {
            old = Path.Combine(Folder, "old.backup");
            await BackUpAsync(pair, old, key);
        }
        else
        {
            Assert.True(new FileInfo(Path.Combine(old, "site.db-wal")).Length > 0);
        }

        foreach (var expected in new[] { 2, 0 })
        {
            var found = await SiteRecovery.RunAsync(options, old, () => key.Text.Reveal(), Cancel);
            Assert.Equal(expected, found.Records.Documents);
        }

        await using var node = await SiteNode.StartAsync(options, Cancel);
        await WaitAsync(pair, "SELECT CASE WHEN COUNT(*) = 2 THEN 1 ELSE 0 END FROM events WHERE type = 'site.records-recovered'");
        Assert.Equal(3, await pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM documents"));
        Assert.Equal(3, await pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM events WHERE type = 'sale.completed'"));
        await WaitAsync(pair, "SELECT COUNT(*) FROM sync_sites WHERE compared_at IS NOT NULL AND differences_json = '[]'");
    }

    [Fact]
    public async Task The_old_computer_is_refused_from_the_moment_support_makes_the_code()
    {
        await using var pair = await SyncPair.OpenAsync(Server);
        await pair.SendAllAsync();
        await SyncSenderTests.SellAsync(pair);
        for (var i = 0; i < 2; i++)
        {
            await CloudNode.ReplaceAsync(SyncSenderTests.Options(pair), pair.Sender.BusinessId, pair.Sender.SiteId, Cancel);
            Assert.Equal("sync.replaced", (await Assert.ThrowsAsync<RefusedException>(pair.SendAllAsync)).Code);
        }

        Assert.Equal(0, await pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM documents"));
        var stranger = pair.Sender with { Key = new SecretText(new string('x', 64)) };
        Assert.Equal("sync.unknown-site", (await Assert.ThrowsAsync<RefusedException>(() => pair.Inbox.CheckSenderAsync(stranger, Cancel))).Code);
    }
}
