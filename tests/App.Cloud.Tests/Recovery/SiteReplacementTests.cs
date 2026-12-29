using App.Site;
using App.Site.Recovery;
using App.Site.Tests;
using Engine.Contracts.Cash;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime;
using Engine.Runtime.Commands;
using Engine.Runtime.Items;
using Engine.Storage;
using Engine.Storage.Backups;
using Engine.Storage.Sql;
using Engine.Storage.Sync;
using Engine.Storage.Tests;
using Engine.Storage.Tests.Documents;
using Engine.Storage.Tests.Sales;
using Engine.Storage.Tests.Sync;
using Engine.Sync;
using Microsoft.Data.Sqlite;
using Modules.Restaurant;

namespace App.Cloud.Tests.Recovery;

public sealed class SiteReplacementTests(PostgresServer server) : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("engine-replacement");

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public void Dispose() => _folder.Delete(recursive: true);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_new_computer_gets_every_record_over_a_breaking_connection_and_sells_on(bool isManagedInCloud)
    {
        await using var pair = await SyncPair.OpenAsync(server);
        await MixedWork.DineAsync(pair.Till);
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
        var now = await ReadRowsAsync(Path.Combine(_folder.FullName, "site.db"), pair);
        foreach (var (table, rows) in old.Where(t => t.Key != "devices" && !(isManagedInCloud && t.Key is "site_settings" or "items")))
        {
            Assert.NotEmpty(rows);
            Assert.True(rows.IsSubsetOf(now[table]), $"{table}: {rows.Except(now[table]).FirstOrDefault()} is missing.");
        }

        // What was recorded in the cloud stays there, and the site knows from the first moment who manages its settings.
        Assert.DoesNotContain(now["audit_entries"], r => r.Contains($"{CloudNode.NodeId}", StringComparison.OrdinalIgnoreCase));
        var version = isManagedInCloud ? await pair.Cloud.ReadAsync<long>("SELECT version FROM settings_versions") : 0;
        Assert.Equal(version, await new RawDatabaseFile(_folder.FullName).ReadAsync("SELECT settings_version FROM sync_state"));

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
        await using var pair = await SyncPair.OpenAsync(server);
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
            old = Path.Combine(_folder.FullName, "old.backup");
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
        await using var pair = await SyncPair.OpenAsync(server);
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

    [Fact]
    public async Task What_was_interrupted_goes_on_where_it_was_without_asking_for_the_code_again()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        await MixedWork.DoAsync(pair.Till);
        await pair.SendAllAsync();
        await using var cloud = await CloudNode.StartAsync(SyncSenderTests.Options(pair), Cancel);
        var code = await CloudNode.ReplaceAsync(SyncSenderTests.Options(pair), pair.Sender.BusinessId, pair.Sender.SiteId, Cancel);
        var options = Options(pair, cloud);

        var dead = new BreakingLine(new Random(1)) { IsCut = request => request > 12 };
        var problem = await Assert.ThrowsAsync<IOException>(() => Replacement(options, code, dead).RunAsync(Cancel));
        Assert.Contains("goes on where it was", problem.Message, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(_folder.FullName, "site.db")));
        if (!OperatingSystem.IsWindows())
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(Path.Combine(_folder.FullName, "replacement")));

        var good = new BreakingLine(new Random(1)) { IsCut = _ => false };
        await Replacement(options, null, good).RunAsync(Cancel);
        Assert.Contains(good.Asked, a => a.Contains("table=items&after=", StringComparison.Ordinal));
        Assert.Equal(["cloud-key", "in-use", "node-id", "site.db"], Directory.GetFiles(_folder.FullName).Select(Path.GetFileName).Order());

        // Someone who types it once more does not lose what is there.
        Assert.Contains("already records", (await Assert.ThrowsAsync<IOException>(() => Replacement(options, code).RunAsync(Cancel))).Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_computer_that_stopped_while_the_files_were_moved_does_not_start_and_can_do_it_again()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        await pair.SendAllAsync();
        await using var cloud = await CloudNode.StartAsync(SyncSenderTests.Options(pair), Cancel);
        var code = await CloudNode.ReplaceAsync(SyncSenderTests.Options(pair), pair.Sender.BusinessId, pair.Sender.SiteId, Cancel);
        var options = Options(pair, cloud);
        await Replacement(options, code).RunAsync(Cancel);
        var node = await File.ReadAllTextAsync(Path.Combine(_folder.FullName, "node-id"), Cancel);
        await File.WriteAllTextAsync(Path.Combine(_folder.FullName, "being-replaced"), string.Empty, Cancel);
        await File.WriteAllTextAsync(Path.Combine(_folder.FullName, "replacement"), $"{code.Text.Reveal()}\n{node}", Cancel);
        File.Copy(Path.Combine(_folder.FullName, "site.db"), Path.Combine(_folder.FullName, "site.db.download"));

        Assert.Contains("do the same again", (await Assert.ThrowsAsync<IOException>(() => SiteNode.StartAsync(options, Cancel))).Message, StringComparison.Ordinal);
        await Replacement(options, null).RunAsync(Cancel);
        await using var started = await SiteNode.StartAsync(options, Cancel);
        Assert.Null(started.Damage);
    }

    [Fact]
    public async Task Records_that_changed_on_the_way_are_never_used()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        await MixedWork.DoAsync(pair.Till);
        await pair.SendAllAsync();
        await using var cloud = await CloudNode.StartAsync(SyncSenderTests.Options(pair), Cancel);
        var code = await CloudNode.ReplaceAsync(SyncSenderTests.Options(pair), pair.Sender.BusinessId, pair.Sender.SiteId, Cancel);
        var liar = new BreakingLine(new Random(1)) { IsCut = _ => false, Change = "stock_entries" };
        var problem = await Assert.ThrowsAsync<IOException>(() => Replacement(Options(pair, cloud), code, liar).RunAsync(Cancel));
        Assert.Contains("stock_entries has", problem.Message, StringComparison.Ordinal);
        Assert.Empty(Directory.GetFiles(_folder.FullName, "site.db*"));

        // The code still works for the same computer.
        await Replacement(Options(pair, cloud), null).RunAsync(Cancel);
    }

    [Fact]
    public async Task A_code_that_does_not_work_is_forgotten_so_that_the_next_one_can_be_typed()
    {
        await using var pair = await SyncPair.OpenAsync(server);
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
        await using var pair = await SyncPair.OpenAsync(server);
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
        await using var pair = await SyncPair.OpenAsync(server);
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

    private static async Task BackUpAsync(SyncPair pair, string file, RecoveryKey key)
    {
        var plain = $"{file}.plain";
        await pair.Till.Site.Raw.ExecuteAsOwnerAsync($"VACUUM INTO '{plain}'");
        await using var content = File.OpenRead(plain);
        await using var backup = File.Create(file);
        await BackupFile.WriteAsync(content, backup, key, new SystemSecretSource(), Cancel);
    }

    /// <summary>The settings move to the cloud, and the owner changes a price there.</summary>
    private static async Task ManageAsync(SyncPair pair)
    {
        await pair.CloudSettings.ManageAsync(pair.Sender.BusinessId, Cancel);
        var site = pair.Till.Site;
        await using var database = new PostgresDatabase(pair.Cloud.AppConnection, CloudNode.NodeId, site.Time, new SystemIdSource(site.Time));
        await new CommandEngine(
            database, site.Time, site.Modules,
            EngineHandlers.CreateAll(new SystemIdSource(site.Time), new SystemSecretSource(), TestSite.FastHasher, new NoticeList(), site.Modules, site.Time))
            .ExecuteAsync(new SaveItem(pair.Till.Small with { Name = "Small tea" }), site.Context(), Cancel);
        Assert.NotEqual(0, await pair.Cloud.ReadAsync<int>($"SELECT COUNT(*) FROM audit_entries WHERE node_id = '{CloudNode.NodeId}'"));
    }

    private sealed class RawDatabaseFile(string folder)
    {
        public async Task<long> ReadAsync(string sql)
        {
            await using var connection = new SqliteConnection($"Data Source={Path.Combine(folder, "site.db")};Pooling=False");
            await connection.OpenAsync(Cancel);
            await using var command = new SqliteCommand(sql, connection);
            return (long)(await command.ExecuteScalarAsync(Cancel))!;
        }
    }

    private static async Task<string> CodeAsync(Func<Task> work) => (await Assert.ThrowsAsync<RefusedException>(work)).Code;

    private static async Task WaitAsync(SyncPair pair, string count)
    {
        for (var i = 0; await pair.Cloud.ReadAsync<int>(count) == 0; i++)
        {
            Assert.True(i < 200, $"Nothing arrived in the cloud: {count}");
            await Task.Delay(50, Cancel);
        }
    }

    private static SiteReplacement Replacement(SiteNodeOptions options, ReplacementCode? code, HttpMessageHandler? line = null, string? text = null) =>
        new(options, () => text ?? code?.Text.Reveal() ?? throw new InvalidOperationException("The code was known."), _ => { })
        {
            Handler = line,
            Wait = (_, _) => Task.CompletedTask,
        };

    /// <summary>Opens the link as the browser does, and signs the owner in.</summary>
    internal static async Task<Screen> SignInAsync(SiteNode node, SyncPair pair, NewAccess access)
    {
        var parts = access.Link.Reveal().Split('/');
        var screen = new Screen(node.Address, pair.Sender.BusinessId, pair.Sender.SiteId) { Device = Guid.Parse(parts[^2]), Key = new SecretText(parts[^1]) };
        await screen.SignInAsync(pair.Till.Site.Staff[StaffRole.Owner], access.Pin);
        return screen;
    }

    private SiteNodeOptions Options(SyncPair pair, CloudNode cloud) =>
        new(_folder.FullName) { Address = "http://127.0.0.1:0", Cloud = cloud.Address, Time = pair.Till.Site.Time, Modules = [new RestaurantModule()] };

    /// <summary>Every row of every table that is sent.</summary>
    private static async Task<Dictionary<string, HashSet<string>>> ReadRowsAsync(string file, SyncPair pair)
    {
        var (all, tables) = (new Dictionary<string, HashSet<string>>(), ((SqliteDatabase)pair.Till.Site.Database).SyncedTables);
        await using var connection = new SqliteConnection($"Data Source={file};Pooling=False");
        await connection.OpenAsync(Cancel);
        var session = new SqlSession(connection, null);
        foreach (var table in tables)
        {
            var row = OutboxTriggers.RowAsJson(await OutboxTriggers.ReadColumnsAsync(session, table, Cancel), string.Empty);
            all[table] = [.. await session.QueryAsync($"SELECT {row} FROM {table}", r => r.GetString(0), Cancel)];
        }

        return all;
    }

    /// <summary>An internet connection that breaks before, during or after an answer.</summary>
    private sealed class BreakingLine : DelegatingHandler
    {
        private int _requests;

        public BreakingLine(Random random)
            : base(new SocketsHttpHandler()) => IsCut = _ => random.Next(3) == 0;

        public Func<int, bool> IsCut { get; init; }

        /// <summary>A table that loses a row on the way.</summary>
        public string? Change { get; init; }

        public int Cuts { get; private set; }

        public List<string> Asked { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Asked.Add(request.RequestUri!.Query);
            var isCut = IsCut(++_requests);
            if (isCut && Cuts++ % 2 == 0) throw new HttpRequestException("Cut before the question.");
            var response = await base.SendAsync(request, cancellationToken);
            var content = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            if (isCut) content = content[..(content.Length / 2)];
            if (Change is not null && request.RequestUri.Query.Contains(Change, StringComparison.Ordinal))
            {
                var rows = await SyncMessage.UnpackRowsAsync(new MemoryStream(content), cancellationToken);
                content = SyncMessage.Pack(rows with { Rows = [.. rows.Rows.Skip(1)] });
            }

            var changed = new HttpResponseMessage(response.StatusCode) { Content = new ByteArrayContent(content) };
            changed.Content.Headers.ContentType = response.Content.Headers.ContentType;
            return changed;
        }
    }
}
