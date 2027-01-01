using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using App.Site.Recovery;
using Engine.Contracts.Cash;
using Engine.Contracts.Sales;
using Engine.Storage.Tests;

namespace App.Site.Tests.Recovery;

public sealed class DamagedSiteTests
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Nothing_can_be_sold_from_damaged_records_and_the_pages_get_all_that_support_needs()
    {
        await using var node = await TestNode.OpenAsync();
        await SiteRestoreTests.SellAsync(node);
        var backup = await SiteWork.BackUpAsync(node);
        await node.RestartAsync(() => DamagedFile.MakeAsync(DatabaseOf(node)));

        Assert.NotNull(node.Node.Damage);
        Assert.Throws<InvalidOperationException>(() => node.Node.Engine);
        Assert.Throws<InvalidOperationException>(() => node.Node.Queries);
        using var screen = node.AddScreen();
        foreach (var operation in new object[] { ApiAnswerTests.Sell(node, 1), new ReadOpenDay() })
            Assert.Equal((HttpStatusCode.ServiceUnavailable, "database.damaged"), await screen.RefusalAsync(operation));
        foreach (var path in new[] { "/v1/health", "/v1/changes", "/screens/start.json", "/v1/site?language=ur" })
        {
            using var response = await screen.Http.GetAsync(path, Cancel);
            Assert.Equal((HttpStatusCode.ServiceUnavailable, "database.damaged"), await Screen.RefusalAsync(response));
        }

        var start = await (await screen.Http.GetAsync("/screens/start.json", Cancel)).Content.ReadFromJsonAsync<JsonElement>(Cancel);
        Assert.Equal((node.Node.Damage, false), (start.GetProperty("details").GetString(), start.GetProperty("hasOnlineCopy").GetBoolean()));

        // Every device in the network gets this answer, so it does not say where the files are.
        Assert.DoesNotContain(Path.GetFileName(backup), $"{start}", StringComparison.Ordinal);
        Assert.InRange(start.GetProperty("newestBackup").GetDateTimeOffset(), DateTimeOffset.UtcNow.AddMinutes(-2), DateTimeOffset.UtcNow);
        Assert.Contains("<html", await screen.Http.GetStringAsync("/", Cancel), StringComparison.Ordinal);
        await node.Node.DisposeAsync();
        Assert.Contains("nothing can be sold", node.ReadLogs(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_damaged_file_is_not_changed_and_selling_goes_on_after_a_restore()
    {
        await using var node = await TestNode.OpenAsync();
        var invoice = await SiteRestoreTests.SellAsync(node);
        var backup = await SiteWork.BackUpAsync(node);
        byte[] before = [];
        await node.RestartAsync(async () =>
        {
            await DamagedFile.MakeAsync(DatabaseOf(node));
            before = await File.ReadAllBytesAsync(DatabaseOf(node), Cancel);
        });
        Assert.NotNull(node.Node.Damage);
        await node.RestartAsync(async () =>
        {
            Assert.Equal(before, await File.ReadAllBytesAsync(DatabaseOf(node), Cancel));
            await SiteRestore.RunAsync(node.Options(), backup, () => null, Cancel);
        });
        Assert.Null(node.Node.Damage);
        var day = (await node.Counter.AskAsync(new ReadOpenDay())).BusinessDate;
        Assert.Equal(invoice, Assert.Single(await node.Counter.AskAsync(new ListSales(day))).InvoiceNumber);
        Assert.NotEqual(invoice, await SiteRestoreTests.SellAsync(node));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_database_that_is_gone_is_no_new_site_if_there_are_backups(bool isEmpty)
    {
        await using var node = await TestNode.OpenAsync();
        await SiteWork.BackUpAsync(node);
        await node.RestartAsync(async () =>
        {
            foreach (var file in Directory.GetFiles(node.Folder, "site.db*")) File.Delete(file);
            if (isEmpty) await File.WriteAllBytesAsync(DatabaseOf(node), [], Cancel);
        });
        Assert.Equal("The file of the database is empty or missing.", node.Node.Damage);
    }

    [Fact]
    public async Task A_file_that_is_no_database_at_all_is_damage_too()
    {
        await using var node = await TestNode.OpenAsync();
        await node.RestartAsync(async () =>
        {
            foreach (var file in Directory.GetFiles(node.Folder, "site.db-*")) File.Delete(file);
            await File.WriteAllTextAsync(DatabaseOf(node), new string('x', 9_000), Cancel);
        });
        Assert.NotNull(node.Node.Damage);
        using var http = new HttpClient { BaseAddress = node.Node.Address };
        var start = await (await http.GetAsync("/screens/start.json", Cancel)).Content.ReadFromJsonAsync<JsonElement>(Cancel);
        Assert.Equal(JsonValueKind.Null, start.GetProperty("newestBackup").ValueKind);
    }

    private static string DatabaseOf(TestNode node) => Path.Combine(node.Folder, "site.db");
}
