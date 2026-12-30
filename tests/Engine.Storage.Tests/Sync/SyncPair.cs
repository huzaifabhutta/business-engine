using System.Text.Json;
using Engine.Contracts.Commands;
using Engine.Contracts.Modules;
using Engine.Contracts.Queries;
using Engine.Contracts.Security;
using Engine.Runtime;
using Engine.Runtime.Commands;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Storage.Sql;
using Engine.Storage.Sync;
using Engine.Storage.Tests.Documents;
using Engine.Storage.Tests.Sales;
using Modules.Restaurant;

namespace Engine.Storage.Tests.Sync;

/// <summary>A site on SQLite and a cloud on PostgreSQL, as they are in real life.</summary>
internal sealed class SyncPair : IAsyncDisposable
{
    public static readonly SecretText Key = new(new string('s', 64));

    private SyncPair(Till till, RawDatabase cloud)
    {
        (Till, Cloud) = (till, cloud);
        CloudDatabase = new PostgresDatabase(cloud.AppConnection, Guid.NewGuid(), till.Site.Time, new SystemIdSource(till.Site.Time));
        Inbox = new CloudInbox(CloudDatabase, till.Site.Modules.Structures, till.Site.Time);
        CloudSettings = new CloudSettings(CloudDatabase, till.Site.Modules.Structures);
        Outbox = new SiteOutbox((SqliteDatabase)till.Site.Database, till.Site.Business, till.Site.Site, till.Site.Time);
    }

    public Till Till { get; }

    public RawDatabase Cloud { get; }

    public PostgresDatabase CloudDatabase { get; }

    public CloudInbox Inbox { get; }

    public CloudSettings CloudSettings { get; }

    public SiteOutbox Outbox { get; }

    public SyncIdentity Sender { get; private set; } = null!;

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public static async Task<SyncPair> OpenAsync(PostgresServer server, params IModule[] others)
    {
        var site = await TestSite.CreateAsync(DatabaseKind.Sqlite, server, [new RestaurantModule(), .. others]);
        site.Submission = Sample.Submission;
        var cloud = await RawDatabase.CreateAsync(DatabaseKind.Postgres, server, modules: site.Modules.Structures);
        var pair = new SyncPair(await Till.OpenAsync(site, ["restaurant", .. others.Select(m => m.Name)]), cloud);
        pair.Sender = new SyncIdentity(site.Business, site.Site, Guid.NewGuid(), Key);
        await pair.Inbox.AllowAsync(site.Business, site.Site, Key, Cancel);
        await pair.Outbox.StartCopyAsync(Cancel);
        return pair;
    }

    public Task<SyncAnswer> ReceiveAsync(SyncBatch batch, SyncIdentity? sender = null) => Inbox.ReceiveAsync(sender ?? Sender, batch, Cancel);

    /// <summary>Sends until the cloud has everything, and gives all batches.</summary>
    public async Task<List<SyncBatch>> SendAllAsync()
    {
        var batches = new List<SyncBatch>();
        while (await Outbox.ReadNextAsync(Cancel) is { } batch)
        {
            batches.Add(batch);
            await Outbox.ConfirmAsync((await ReceiveAsync(batch)).LastNumber, Cancel);
        }

        return batches;
    }

    /// <summary>Asks the cloud what a person at the site would ask there.</summary>
    public Task<TResult> AskCloudAsync<TResult>(IQuery<TResult> query)
    {
        var site = Till.Site;
        return new QueryEngine(CloudDatabase, site.Time, site.Modules, Runtime.EngineHandlers.CreateQueries(site.Modules))
            .AskAsync(query, new QueryContext(site.Business, site.Site, site.Device, site.User), Cancel);
    }

    /// <summary>Brings the settings of the cloud to the site.</summary>
    public async Task<bool> DownloadAsync(bool isComplete = false)
    {
        var after = isComplete ? 0 : (await Outbox.ReadSettingsVersionAsync(Cancel)).Version;
        return await Till.SendAsync(new ReceiveSettings((await CloudSettings.ReadAsync(Sender, after, Cancel))!));
    }

    /// <summary>Changes something in the cloud itself, as the owner.</summary>
    public Task<TResult> SendToCloudAsync<TResult>(ICommand<TResult> command) => new CommandEngine(
        CloudDatabase, Till.Site.Time, Till.Site.Modules,
        EngineHandlers.CreateAll(new SystemIdSource(Till.Site.Time), new SystemSecretSource(), TestSite.FastHasher, new NoticeList(), Till.Site.Modules, Till.Site.Time))
        .ExecuteAsync(command, Till.Site.Context(), Cancel);

    /// <summary>Compares every row of every sent table.</summary>
    public async Task CheckSameAsync()
    {
        foreach (var table in ((SqliteDatabase)Till.Site.Database).SyncedTables) await CheckSameAsync(table);
    }

    public async Task CheckSameAsync(string table)
    {
        var (here, there) = (await ReadAsync(Till.Site.Raw, table), await ReadAsync(Cloud, table));
        Assert.True(here.SequenceEqual(there), $"{table}: {here.Count} rows at the site, {there.Count} in the cloud. First difference: "
            + $"{here.Except(there).FirstOrDefault()} / {there.Except(here).FirstOrDefault()}");
    }

    public async ValueTask DisposeAsync()
    {
        await CloudDatabase.DisposeAsync();
        await Cloud.DisposeAsync();
        await Till.DisposeAsync();
    }

    private static async Task<List<string>> ReadAsync(RawDatabase raw, string table)
    {
        await using var connection = await raw.OpenAsync(asOwner: true);
        var session = new SqlSession(connection, null);
        if (raw.Kind == DatabaseKind.Postgres) await session.ExecuteAsync("SET row_security = off", Cancel);
        var row = raw.Kind == DatabaseKind.Sqlite
            ? OutboxTriggers.RowAsJson(await OutboxTriggers.ReadColumnsAsync(session, table, Cancel), string.Empty) : "row_to_json(t)::text";
        var rows = await session.QueryAsync($"SELECT {row} FROM {table} t", r => Normalize(r.GetString(0)), Cancel);
        return [.. rows.Order(StringComparer.Ordinal)];
    }

    // The two databases write IDs differently.
    private static string Normalize(string json) => string.Join(", ", JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json)!
        .OrderBy(p => p.Key, StringComparer.Ordinal)
        .Select(p => $"{p.Key}={(p.Value.ValueKind == JsonValueKind.String && Guid.TryParse(p.Value.GetString(), out var id) ? id : p.Value)}"));
}
