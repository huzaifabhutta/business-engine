using Engine.Core.Refusals;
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
        await CloudInboxTests.WorkAsync(pair.Till);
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
}
