using Engine.Runtime.Recovery;
using Engine.Storage.Sql;
using Engine.Storage.Sync;
using Engine.Storage.Tests.Sales;
using Engine.Storage.Tests.Sync;
using Microsoft.Data.Sqlite;
using Modules.Restaurant;

namespace Engine.Storage.Tests.Recovery;

/// <summary>A computer that sent its records and then lost its connection, and the one that replaced it with what the cloud had.</summary>
internal sealed class ReplacedPair : IAsyncDisposable
{
    private static readonly string[] AboutThisComputer = ["commands", "counters", "outbox", "sync_state", "events", "audit_entries", "audit_ends"];
    private readonly SyncPair _pair;

    private ReplacedPair(SyncPair pair, TestSite site) => (_pair, New) = (pair, site);

    public Till Old => _pair.Till;

    public TestSite New { get; }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    /// <param name="server">Holds the cloud.</param>
    /// <param name="before">Happens at the old computer while it is still connected.</param>
    /// <param name="daysLater">When the new computer begins.</param>
    public static async Task<ReplacedPair> OpenAsync(PostgresServer server, Func<Till, Task>? before = null, int daysLater = 0)
    {
        var pair = await SyncPair.OpenAsync(server);
        if (before is not null) await before(pair.Till);
        await pair.SendAllAsync();
        var raw = RawDatabase.CreateEmpty();
        await pair.Till.Site.Raw.ExecuteAsOwnerAsync($"VACUUM INTO '{Path.Combine(raw.Folder, "site.db")}'");
        var site = TestSite.On(raw);
        await site.InstallAsync(new RestaurantModule());
        site.ActAs(pair.Till.Site);
        site.Time.Now += TimeSpan.FromDays(daysLater);
        await site.SendAsync(new ContinueSite(ContinueReason.Replaced, site.Time.Now));
        return new ReplacedPair(pair, site);
    }

    /// <summary>Both clocks go on.</summary>
    public void Wait(TimeSpan time)
    {
        Old.Site.Time.Now += time;
        New.Time.Now += time;
    }

    public async Task<RecoveredRecords> RecoverAsync() => await New.SendAsync(new RecoverRecords(await ReadUnsentAsync()));

    public Task<UnsentRecords> ReadUnsentAsync() => new UnsentReader((SqliteDatabase)Old.Site.Database, New.Business, New.Site).ReadAsync(Cancel);

    /// <summary>Every row of every table that is not about the computer itself.</summary>
    public static async Task<Dictionary<string, HashSet<string>>> ReadRowsAsync(TestSite site)
    {
        var all = new Dictionary<string, HashSet<string>>();
        await using var connection = await site.Raw.OpenAsync();
        var session = new SqlSession((SqliteConnection)connection, null);
        foreach (var table in ((SqliteDatabase)site.Database).SyncedTables.Except(AboutThisComputer))
        {
            var row = OutboxTriggers.RowAsJson(await OutboxTriggers.ReadColumnsAsync(session, table, Cancel), string.Empty);
            all[table] = [.. await session.QueryAsync($"SELECT {row} FROM {table}", r => r.GetString(0), Cancel)];
        }

        return all;
    }

    public async ValueTask DisposeAsync()
    {
        await New.DisposeAsync();
        await _pair.DisposeAsync();
    }
}
