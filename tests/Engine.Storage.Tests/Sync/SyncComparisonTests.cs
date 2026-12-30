using Engine.Contracts.Queries;
using Engine.Contracts.Sync;
using Engine.Core.Refusals;
using Engine.Runtime.Queries;
using Engine.Storage.Sync;

namespace Engine.Storage.Tests.Sync;

public sealed class SyncComparisonTests(PostgresServer server)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Records_that_only_the_cloud_has_are_found_too()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        await SiteOutboxTests.SellAsync(pair.Till);
        await pair.SendAllAsync();
        var figures = (await pair.Outbox.ReadFiguresAsync(Cancel))!;
        var less = figures with { Figures = [.. figures.Figures.Where(f => f.Table != "cash_entries")] };
        var differences = await pair.Inbox.CompareAsync(pair.Sender, less, Cancel);
        Assert.Contains(differences, d => d is { Table: "cash_entries", Figure: "rows", AtSite: 0, InCloud: > 0 });
        Assert.All(differences, d => Assert.Equal("cash_entries", d.Table));
    }

    [Fact]
    public async Task Every_table_that_belongs_to_the_site_is_compared()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        await MixedWork.DoAsync(pair.Till);
        await pair.SendAllAsync();
        var compared = (await pair.Outbox.ReadFiguresAsync(Cancel))!.Figures.Select(f => f.Table).ToHashSet();
        var filled = new List<string>();
        foreach (var table in SyncedTables.Engine)
            if (await pair.Till.Site.Raw.ReadAsync<int>($"SELECT COUNT(*) FROM {table}") > 0) filled.Add(table);

        // The items and customers belong to all sites of a business together.
        Assert.Equal(["contacts", "items"], filled.Except(compared).Order());
    }

    [Fact]
    public async Task Nothing_is_compared_while_records_wait_or_the_cloud_is_elsewhere()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        Assert.Null(await pair.Outbox.ReadFiguresAsync(Cancel));
        await pair.SendAllAsync();
        var figures = (await pair.Outbox.ReadFiguresAsync(Cancel))!;
        await SiteOutboxTests.SellAsync(pair.Till);
        Assert.Null(await pair.Outbox.ReadFiguresAsync(Cancel));
        await pair.SendAllAsync();
        var refusal = await Assert.ThrowsAsync<RefusedException>(() => pair.Inbox.CompareAsync(pair.Sender, figures, Cancel));
        Assert.Equal("sync.other-position", refusal.Code);
    }

    [Fact]
    public async Task Staff_see_when_it_last_worked_how_much_waits_and_what_is_wrong()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        var site = pair.Till.Site;
        var queries = new QueryEngine(site.Database, site.Time, site.Modules, Runtime.EngineHandlers.CreateQueries(site.Modules));
        var @operator = new QueryContext(site.Business, site.Site, site.Device, site.User);
        Task<SyncState> ReadAsync() => queries.AskAsync(new ReadSyncState(), @operator, Cancel);

        var before = await ReadAsync();
        Assert.Equal((true, null, null), (before.IsStarted, before.LastSuccessAt, before.Problem));
        Assert.True(before.WaitingCount > 0);

        await pair.SendAllAsync();
        await pair.Outbox.NoteComparisonAsync(2, Cancel);
        var sentAt = site.Time.Now;
        Assert.Equal(new SyncState(true, sentAt, 0, null, sentAt, 2), await ReadAsync());

        site.Time.Now += TimeSpan.FromHours(1);
        await SiteOutboxTests.SellAsync(pair.Till);
        await pair.Outbox.NoteProblemAsync("sync.no-connection", Cancel);
        var after = await ReadAsync();
        Assert.Equal((sentAt, "sync.no-connection"), (after.LastSuccessAt, after.Problem));
        Assert.True(after.WaitingCount > 5);

        // The cloud itself sends nothing.
        Assert.Equal(new SyncState(false, null, 0, null, null, 0), await pair.AskCloudAsync(new ReadSyncState()));
    }
}
