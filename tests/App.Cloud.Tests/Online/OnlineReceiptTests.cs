using System.Text.Json;
using Engine.Contracts.Receipts;
using Engine.Contracts.Sales;
using Engine.Storage.Tests;
using Engine.Storage.Tests.Sales;

namespace App.Cloud.Tests.Online;

public sealed class OnlineReceiptTests(PostgresServer server)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_receipt_from_the_cloud_is_a_duplicate_even_when_the_site_has_given_out_none()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        using var owner = await cloud.JoinAsync();
        var sale = await SellAsync(cloud);
        await cloud.Pair.SendAllAsync();

        var first = await owner.DoAsync("CopyReceipt", new { documentId = sale });
        Assert.Equal((2, "Ayesha"), (first.GetProperty("copyNumber").GetInt32(), first.GetProperty("issuedBy").GetString()));
        Assert.Equal(3, (await owner.DoAsync("CopyReceipt", new { documentId = sale })).GetProperty("copyNumber").GetInt32());

        // Apart from the copy, it is the receipt of the site.
        var own = JsonSerializer.SerializeToElement(await cloud.Pair.Till.SendAsync(new IssueReceipt(sale, ReceiptMedium.Paper)), Web.Json.ApiJson.Options);
        foreach (var part in new[] { "invoiceNumber", "completedAt", "header", "lines", "net", "tax", "total", "payments", "labels", "notes" })
            Assert.Equal(own.GetProperty(part).GetRawText(), first.GetProperty(part).GetRawText());
        Assert.Equal("receipt.document-unknown", await owner.RefusalAsync("commands/CopyReceipt", new { documentId = Guid.NewGuid() }));
    }

    [Fact]
    public async Task Copies_of_the_cloud_never_take_a_number_from_the_site()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        using var owner = await cloud.JoinAsync();
        var (pair, sale) = (cloud.Pair, await SellAsync(cloud));
        await pair.SendAllAsync();
        for (var i = 0; i < 3; i++) await owner.DoAsync("CopyReceipt", new { documentId = sale });

        // The site knows nothing of them, and goes on with 1 and 2.
        Assert.Equal(1, (await pair.Till.SendAsync(new IssueReceipt(sale, ReceiptMedium.Paper))).CopyNumber);
        Assert.Equal(2, (await pair.Till.SendAsync(new IssueReceipt(sale, ReceiptMedium.Paper))).CopyNumber);
        await pair.SendAllAsync();
        await pair.CheckSameAsync("receipt_issues");
        await pair.CheckSameAsync("exception_entries");
        using var connection = new Engine.Sync.CloudConnection(cloud.Node.Address, pair.Sender);
        Assert.Empty((await SyncSenderTests.Sender(pair, connection).CompareIfDueAsync(Cancel))!);

        // 2 of the site and 3 of the cloud came before.
        Assert.Equal(6, (await owner.DoAsync("CopyReceipt", new { documentId = sale })).GetProperty("copyNumber").GetInt32());
    }

    [Fact]
    public async Task Each_copy_is_counted_in_the_owners_report()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        using var owner = await cloud.JoinAsync();
        var sale = await SellAsync(cloud);
        await cloud.Pair.SendAllAsync();
        for (var i = 0; i < 2; i++) await owner.DoAsync("CopyReceipt", new { documentId = sale });

        var site = Assert.Single((await owner.AskAsync("ReadNight", new { date = (string?)null })).GetProperty("sites").EnumerateArray());
        var notice = Assert.Single(site.GetProperty("exceptions").EnumerateArray(), e => e.GetProperty("kind").GetString() == "DuplicateReceipt");
        Assert.Equal(("Ayesha", 2), (notice.GetProperty("person").GetString(), notice.GetProperty("count").GetInt32()));
        Assert.Equal(2, await cloud.Pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM audit_entries WHERE action = 'receipt.copied-online'"));
    }

    private static async Task<Guid> SellAsync(OnlineCloud cloud)
    {
        var sale = cloud.Pair.Till.Example(Till.Pay(PaymentMethod.Cash, 2_204));
        await cloud.Pair.Till.SendAsync(new CompleteSale(sale));
        return sale.SaleId;
    }
}
