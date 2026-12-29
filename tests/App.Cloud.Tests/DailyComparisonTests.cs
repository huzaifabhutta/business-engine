using System.Text.Json;
using Engine.Contracts.Sales;
using Engine.Storage.Sync;
using Engine.Storage.Tests;
using Engine.Storage.Tests.Sync;
using Engine.Sync;

namespace App.Cloud.Tests;

public sealed class DailyComparisonTests(PostgresServer server)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("DELETE FROM document_payments WHERE document_id = '{sale}'", "document_payments", "rows", 1, 0)]
    [InlineData("UPDATE documents SET net_paisa = net_paisa + 1 WHERE document_id = '{sale}'", "documents", "net_paisa", 190_000, 190_001)]
    [InlineData("UPDATE document_lines SET quantity_thousandths = quantity_thousandths + 500 WHERE document_id = '{sale}' AND position = 1", "document_lines", "quantity_thousandths", null, null)]
    public async Task A_record_that_was_removed_or_changed_in_the_cloud_is_found_with_its_day(string damage, string table, string figure, int? atSite, int? inCloud)
    {
        await using var pair = await SyncPair.OpenAsync(server);
        await using var cloud = await CloudNode.StartAsync(SyncSenderTests.Options(pair), Cancel);
        using var connection = new CloudConnection(cloud.Address, pair.Sender);
        var sender = SyncSenderTests.Sender(pair, connection);
        await SyncSenderTests.SellAsync(pair);
        pair.Till.Site.Time.Now += TimeSpan.FromDays(1);
        var sale = pair.Till.Example(Engine.Storage.Tests.Sales.Till.Pay(PaymentMethod.Cash, 2_204));
        await pair.Till.SendAsync(new CompleteSale(sale));
        await sender.SendAllAsync(sayHello: false, Cancel);
        Assert.Empty(await sender.CompareIfDueAsync(Cancel) ?? throw new InvalidOperationException("It was due."));
        Assert.Equal(("[]", 0), await NotedAsync(pair));

        await pair.Cloud.TamperAsync(table, damage.Replace("{sale}", $"{sale.SaleId}", StringComparison.Ordinal));
        Assert.Null(await sender.CompareIfDueAsync(Cancel));
        pair.Till.Site.Time.Now += TimeSpan.FromDays(1);
        var difference = Assert.Single((await sender.CompareIfDueAsync(Cancel))!);
        var day = await pair.Till.Site.Raw.ReadAsync<string>($"SELECT business_date FROM documents WHERE document_id = '{pair.Till.Site.Raw.Id(sale.SaleId)}'");
        Assert.Equal((table, day, figure), (difference.Table, difference.BusinessDate, difference.Figure));
        if (atSite is not null) Assert.Equal((atSite, inCloud), ((int?)difference.AtSite, (int?)difference.InCloud));
        var (inTheCloud, count) = await NotedAsync(pair);
        Assert.Equal(1, count);
        Assert.Equal([difference], JsonSerializer.Deserialize<SyncDifference[]>(inTheCloud)!);
    }

    [Fact]
    public async Task The_sender_compares_once_a_day_by_itself_and_reports_differences()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        await using var cloud = await CloudNode.StartAsync(SyncSenderTests.Options(pair), Cancel);
        using var connection = new CloudConnection(cloud.Address, pair.Sender);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
        await SyncSenderTests.SellAsync(pair);
        await pair.SendAllAsync();
        await pair.Cloud.TamperAsync("cash_entries", "DELETE FROM cash_entries");
        var (reports, rounds) = (new List<string>(), 0);
        await new SyncSender(
            pair.Outbox, connection, SyncSenderTests.NoSettings, SyncSenderTests.NoChange,
            async (_, _) =>
            {
                pair.Till.Site.Time.Now += TimeSpan.FromHours(5);
                if (++rounds == 10) await stop.CancelAsync();
                stop.Token.ThrowIfCancellationRequested();
            },
            () => 50, (code, problem) => reports.Add($"{code}: {problem.Message}")).RunAsync(stop.Token);
        Assert.Equal(2, reports.Count);
        Assert.All(reports, r => Assert.StartsWith("sync.differences: ", r, StringComparison.Ordinal));
        Assert.Contains("rows in cash_entries of 20", reports[0], StringComparison.Ordinal);
    }

    private static async Task<(string InCloud, int AtSite)> NotedAsync(SyncPair pair)
    {
        await using var connection = await pair.Cloud.OpenAsync(asOwner: true);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT differences_json FROM sync_sites WHERE compared_at IS NOT NULL";
        return ((string)(await command.ExecuteScalarAsync(Cancel))!,
            await pair.Till.Site.Raw.ReadAsync<int>("SELECT difference_count FROM sync_state WHERE compared_at IS NOT NULL"));
    }
}
