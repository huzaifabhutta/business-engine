using App.Site;
using App.Site.Recovery;
using App.Site.Tests;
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
using Engine.Storage.Tests.Sync;
using Engine.Sync;
using Microsoft.Data.Sqlite;
using Modules.Restaurant;

namespace App.Cloud.Recovery.Tests.Recovery;

/// <summary>What the tests of a new computer for a site need. They stand in two classes, so that they run side by side.</summary>
public abstract class ReplacementWork(PostgresServer server) : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("engine-replacement");

    private protected static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private protected PostgresServer Server => server;

    private protected string Folder => _folder.FullName;

    public void Dispose()
    {
        _folder.Delete(recursive: true);
        GC.SuppressFinalize(this);
    }

    private protected static async Task BackUpAsync(SyncPair pair, string file, RecoveryKey key)
    {
        var plain = $"{file}.plain";
        await pair.Till.Site.Raw.ExecuteAsOwnerAsync($"VACUUM INTO '{plain}'");
        await using var content = File.OpenRead(plain);
        await using var backup = File.Create(file);
        await BackupFile.WriteAsync(content, backup, key, new SystemSecretSource(), Cancel);
    }

    /// <summary>The settings move to the cloud, and the owner changes a price there.</summary>
    private protected static async Task ManageAsync(SyncPair pair)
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

    private protected sealed class RawDatabaseFile(string folder)
    {
        public async Task<long> ReadAsync(string sql)
        {
            await using var connection = new SqliteConnection($"Data Source={Path.Combine(folder, "site.db")};Pooling=False");
            await connection.OpenAsync(Cancel);
            await using var command = new SqliteCommand(sql, connection);
            return (long)(await command.ExecuteScalarAsync(Cancel))!;
        }
    }

    private protected static async Task<string> CodeAsync(Func<Task> work) => (await Assert.ThrowsAsync<RefusedException>(work)).Code;

    private protected static async Task WaitAsync(SyncPair pair, string count)
    {
        for (var i = 0; await pair.Cloud.ReadAsync<int>(count) == 0; i++)
        {
            Assert.True(i < 200, $"Nothing arrived in the cloud: {count}");
            await Task.Delay(50, Cancel);
        }
    }

    private protected static SiteReplacement Replacement(SiteNodeOptions options, ReplacementCode? code, HttpMessageHandler? line = null, string? text = null) =>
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

    private protected SiteNodeOptions Options(SyncPair pair, CloudNode cloud) =>
        new(Folder) { Address = "http://127.0.0.1:0", Cloud = cloud.Address, Time = pair.Till.Site.Time, Modules = [new RestaurantModule()] };

    /// <summary>Every row of every table that is sent.</summary>
    private protected static async Task<Dictionary<string, HashSet<string>>> ReadRowsAsync(string file, SyncPair pair)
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
    private protected sealed class BreakingLine : DelegatingHandler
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
