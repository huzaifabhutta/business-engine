using Engine.Contracts.Receipts;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Contracts.Settings;
using Engine.Storage.Tests.Sales;
using Engine.Storage.Tests.Sync;

namespace Engine.Storage.Tests.Settings;

public sealed class ReceiptDesignTests(PostgresServer server)
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly string Logo = Convert.ToBase64String([.. Png, 1, 2, 3]);

    [Theory]
    [OnEachDatabase]
    public async Task The_logo_and_the_closing_line_are_saved_without_spaces_and_everything_else_stays(DatabaseKind kind)
    {
        await using var site = await TestSite.CreateAsync(kind, server);
        await site.SetUpAsync();
        var profile = await site.AskAsync(new ReadSiteProfile());
        Assert.Equal(new ReceiptDesign(null, null), await site.AskAsync(new ReadReceiptDesign()));

        await site.SendAsync(new SaveReceiptDesign(Logo, "  Thank you for your visit. "));
        Assert.Equal(new ReceiptDesign(Logo, "Thank you for your visit."), await site.AskAsync(new ReadReceiptDesign()));
        var after = await site.AskAsync(new ReadSiteProfile());
        Assert.Equal(profile with { TaxRates = after.TaxRates }, after);
        Assert.Equal(1, await site.Raw.ReadAsync<int>("SELECT COUNT(*) FROM audit_entries WHERE action = 'settings.receipt-saved'"));

        // Another change of the settings does not lose them.
        await site.SendAsync(new SaveSiteProfile("Karachi Grill", "Gulberg", "Lahore", null, "en", 10));
        Assert.Equal(Logo, (await site.AskAsync(new ReadReceiptDesign())).Logo);
        await site.SendAsync(new SaveReceiptDesign("", " "));
        Assert.Equal(new ReceiptDesign(null, null), await site.AskAsync(new ReadReceiptDesign()));
    }

    [Fact]
    public async Task What_could_not_be_printed_is_refused()
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Sqlite, server);
        Assert.Equal("settings.logo-unreadable", await till.RefusalAsync(new SaveReceiptDesign("not Base64!", null)));
        Assert.Equal("settings.logo-unreadable", await till.RefusalAsync(new SaveReceiptDesign(Convert.ToBase64String([0xFF, 0xD8, 0xFF, 0xE0]), null)));
        Assert.Equal("settings.logo-large", await till.RefusalAsync(new SaveReceiptDesign(Convert.ToBase64String([.. Png, .. new byte[29_993]]), null)));
        Assert.Equal("settings.logo-large", await till.RefusalAsync(new SaveReceiptDesign(new string('A', 4_000_000), null)));
        Assert.Equal("settings.closing-line-invalid", await till.RefusalAsync(new SaveReceiptDesign(null, "Open\u001bp the drawer")));
        Assert.Equal("settings.closing-line-invalid", await till.RefusalAsync(new SaveReceiptDesign(null, new string('x', 121))));
        await till.SendAsync(new SaveReceiptDesign(Convert.ToBase64String([.. Png, .. new byte[29_992]]), new string('x', 120)));
    }

    [Fact]
    public async Task Everyone_who_sells_reads_it_and_only_an_owner_changes_it()
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Sqlite, server);
        foreach (var role in new[] { StaffRole.Operator, StaffRole.Manager })
        {
            till.Site.Role = role;
            Assert.Equal("permission.missing", await till.RefusalAsync(new SaveReceiptDesign(null, "Thank you")));
            Assert.Null((await till.Site.AskAsync(new ReadReceiptDesign())).ClosingLine);
        }
    }

    [Fact]
    public async Task A_receipt_keeps_the_closing_line_from_the_day_of_the_sale()
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Sqlite, server);
        var plain = await SellAsync(till);
        await till.SendAsync(new SaveReceiptDesign(null, "Eid Mubarak"));
        var festive = await SellAsync(till);
        await till.SendAsync(new SaveReceiptDesign(null, "Thank you"));

        Assert.False((await CopyAsync(till, plain)).Labels.ContainsKey("Closing"));
        Assert.Equal("Eid Mubarak", (await CopyAsync(till, festive)).Labels["Closing"]);
        Assert.Equal("Thank you", (await CopyAsync(till, await SellAsync(till))).Labels["Closing"]);
    }

    [Fact]
    public async Task It_travels_to_the_cloud_and_what_is_changed_there_comes_back()
    {
        await using var pair = await SyncPair.OpenAsync(server);
        await pair.Till.SendAsync(new SaveReceiptDesign(Logo, "Thank you"));
        await pair.SendAllAsync();
        Assert.Equal(new ReceiptDesign(Logo, "Thank you"), await pair.AskCloudAsync(new ReadReceiptDesign()));

        await pair.CloudSettings.ManageAsync(pair.Sender.BusinessId, TestContext.Current.CancellationToken);
        await pair.DownloadAsync();
        Assert.Equal("settings.managed-in-cloud", await pair.Till.RefusalAsync(new SaveReceiptDesign(null, null)));
        await pair.SendToCloudAsync(new SaveReceiptDesign(null, "See you soon"));
        await pair.DownloadAsync();
        Assert.Equal(new ReceiptDesign(null, "See you soon"), await pair.Till.Site.AskAsync(new ReadReceiptDesign()));
    }

    private static async Task<Guid> SellAsync(Till till)
    {
        var sale = till.Example(Till.Pay(PaymentMethod.Cash, 2_204));
        await till.SendAsync(new CompleteSale(sale));
        return sale.SaleId;
    }

    private static Task<Receipt> CopyAsync(Till till, Guid sale) => till.SendAsync(new IssueReceipt(sale, ReceiptMedium.Paper));
}
