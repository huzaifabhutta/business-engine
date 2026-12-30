using App.Cloud.Tests.Requests;
using App.Site;
using Engine.Contracts.Cash;
using Engine.Contracts.Commands;
using Engine.Contracts.Queries;
using Engine.Contracts.Reports;
using Engine.Contracts.Sales;
using Engine.Contracts.Settings;
using Engine.Contracts.Tax;
using Engine.Storage.Tests;
using Engine.Storage.Tests.Sales;
using Engine.Storage.Tests.Sync;
using Modules.Restaurant;

namespace App.Cloud.Tests;

/// <summary>The cloud hears of a site when it goes live, and never of what was tried out before.</summary>
public sealed class LiveOnlineTests(PostgresServer server)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Only_real_sales_reach_the_cloud_and_its_reports()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        var options = SyncSenderTests.Options(pair) with { Time = TimeProvider.System };
        await using var cloud = await CloudNode.StartAsync(options, Cancel);
        var folder = pair.Till.Site.Raw.Folder;
        var key = await CloudNode.AllowAsync(options, pair.Sender.BusinessId, pair.Sender.SiteId, Cancel);
        await File.WriteAllTextAsync(Path.Combine(folder, "node-id"), $"{Guid.NewGuid()}", Cancel);
        await File.WriteAllTextAsync(Path.Combine(folder, "cloud-key"), key.Reveal(), Cancel);
        await using var site = await RunningSite.StartAsync(
            new SiteNodeOptions(folder) { Address = "http://127.0.0.1:0", Cloud = cloud.Address, Modules = [new RestaurantModule()], Connectors = TestSite.Connectors }, _ => { }, Cancel);

        var practised = await SellAsync();
        var today = (await AskAsync(new ReadOpenDay())).BusinessDate;
        await SendAsync(new ChangeTaxRates(today, [new("standard", "Cash", 16), new("standard", "Digital", 8)], IsConfirmed: true));
        var open = await AskAsync(new ReadOpenDay());
        await SendAsync(new CloseDay(open.BusinessDate, [.. open.Holders.Select(h => new CashCount(h.HolderId, 2_204))]));

        // Much longer than a sale of a live site needs.
        await Task.Delay(TimeSpan.FromSeconds(3), Cancel);
        Assert.Equal(0, await pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM documents"));
        Assert.Equal(0, await pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM site_settings"));

        var before = site.Node;
        await SendAsync(new GoLive(new Dictionary<string, string> { ["1"] = "700001", ["2"] = "700002" }));
        await HandoverSite.UntilAsync(() => Task.FromResult(!ReferenceEquals(before, site.Node)), 10, "The site did not start again.");
        var real = await SellAsync();
        await HandoverSite.UntilAsync(async () => await pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM documents") > 0, 10, "The real sale did not reach the cloud.");
        await Task.Delay(TimeSpan.FromSeconds(1), Cancel);
        Assert.Equal(1, await pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM documents"));
        Assert.Equal(1, await pair.Cloud.ReadAsync<int>($"SELECT COUNT(*) FROM documents WHERE document_id = '{real}' AND is_test_mode = 0"));
        Assert.Equal(0, await pair.Cloud.ReadAsync<int>($"SELECT COUNT(*) FROM events WHERE payload_json LIKE '%{practised}%'"));
        foreach (var report in new[] { "SalesSummary", "Payments", "Tax" })
        {
            var wish = new RunReport(report, [pair.Sender.SiteId], today.AddDays(-365), today.AddDays(1));
            Assert.Equal(await ReadAsync(AskAsync(wish)), await ReadAsync(pair.AskCloudAsync(wish)));
        }

        async Task<Guid> SellAsync()
        {
            var sale = pair.Till.Example(Till.Pay(PaymentMethod.Cash, 2_204));
            await SendAsync(new CompleteSale(sale));
            return sale.SaleId;
        }

        Task<TResult> SendAsync<TResult>(ICommand<TResult> command) =>
            site.Node.Engine.ExecuteAsync(command, pair.Till.Site.Context() with { OccurredAt = DateTimeOffset.UtcNow }, Cancel);
        Task<TResult> AskAsync<TResult>(IQuery<TResult> query)
        {
            var till = pair.Till.Site;
            return site.Node.Queries.AskAsync(query, new QueryContext(till.Business, till.Site, till.Device, till.User), Cancel);
        }

        static async Task<string> ReadAsync(Task<ReportTable> table) => System.Text.Json.JsonSerializer.Serialize((await table).Rows);
    }
}
