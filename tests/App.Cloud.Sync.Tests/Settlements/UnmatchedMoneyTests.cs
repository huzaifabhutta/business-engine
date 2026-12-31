using System.Text.Json;
using Engine.Contracts.Commands;
using Engine.Contracts.Reports;
using Engine.Storage.Tests;

namespace App.Cloud.Sync.Tests.Settlements;

public sealed class UnmatchedMoneyTests(PostgresServer server)
{
    [Fact]
    public async Task The_report_the_owners_page_and_the_night_agree()
    {
        await using var shop = await SettlementCloud.StartAsync(server, "A-1", "A-2", null);
        var second = await shop.Cloud.AddSiteAsync(shop.Owner.Business, "Second");
        await MoveAsync(shop, shop.Sales[2], second);
        await shop.ReceiveAsync(2_052, "A-1");
        await shop.ReceiveAsync(99, "Z-9", "2026-12-30");

        // The page shows all sites, and so does the report when it is asked for all.
        var page = await shop.ReadAsync(withMatched: false);
        var rows = await RowsAsync(shop, shop.Owner.Site, second);
        Assert.Equal(
            page.GetProperty("expected").EnumerateArray().Where(p => Text(p, "status") == "Missing")
                .Select(p => $"{Text(p, "siteId")} {Text(p, "date")} {Text(p, "invoiceNumber")} {Text(p, "reference")} {Text(p, "amount")} ").Order(),
            rows.Where(r => r.StartsWith(shop.Owner.Site.ToString(), StringComparison.Ordinal) || r.StartsWith(second.ToString(), StringComparison.Ordinal)).Order());
        Assert.Equal(" 2026-12-30  Z-9  99.00", Assert.Single(rows, r => r[0] == ' '));
        Assert.Equal(3, rows.Count);

        // What is still on its way, was set aside or is from another time does not belong here.
        await MoveAsync(shop, shop.Sales[1], shop.Owner.Site, "2027-01-02");
        await shop.ReceiveAsync(55, "Aside");
        await shop.DecideAsync("SetSettlementAside", new { settlementId = await shop.MoneyAsync(), reason = "A test of the bank" });
        await shop.ReceiveAsync(77, "Early", "2026-11-30");
        Assert.Equal(["Matched", "Missing", "Waiting"], (await shop.StatesAsync()).Payments.Split(' ').Order());
        Assert.Equal(rows.Where(r => !r.Contains("A-2", StringComparison.Ordinal)), await RowsAsync(shop, shop.Owner.Site, second));
        Assert.Equal([$"{second} 1 2052.00"], await NightAsync(shop, "2027-01-02"));
        await MoveAsync(shop, shop.Sales[1], shop.Owner.Site, "2026-12-28");

        // Money without a sale belongs to no site, so it is shown whichever site is asked for.
        Assert.Equal(rows.Where(r => !r.StartsWith(second.ToString(), StringComparison.Ordinal)), await RowsAsync(shop, shop.Owner.Site));

        var both = new[] { $"{shop.Owner.Site} 1 2052.00", $"{second} 1 2052.00" }.Order();
        Assert.Equal(both, (await NightAsync(shop, "2026-12-28")).Order());
        Assert.Equal(both, (await NightAsync(shop, "2027-01-26")).Order());
        Assert.Empty(await NightAsync(shop, "2027-01-27"));
        Assert.Empty(await NightAsync(shop, "2026-12-27"));
    }

    [Fact]
    public async Task The_night_is_silent_about_methods_whose_money_nobody_compares()
    {
        await using var shop = await SettlementCloud.StartAsync(server, "A-1");
        Assert.Single(await RowsAsync(shop, shop.Owner.Site));
        Assert.Empty(await NightAsync(shop, "2026-12-28"));

        await shop.Owner.DoAsync("EnterSettlement", new { method = "Raast", date = "2026-12-29", amount = 5, reference = "R" });
        Assert.Empty(await NightAsync(shop, "2026-12-28"));

        await shop.ReceiveAsync(99, "Z-9");
        Assert.Equal([$"{shop.Owner.Site} 1 2052.00"], await NightAsync(shop, "2026-12-28"));
    }

    [Fact]
    public async Task Only_the_cloud_offers_the_report()
    {
        await using var shop = await SettlementCloud.StartAsync(server);
        Assert.Contains("UnmatchedMoney", (await shop.Owner.AskAsync("ListReports", new { })).EnumerateArray().Select(r => Text(r, "name")));
        Assert.Equal("settlement.period-too-long", await shop.Owner.RefusalAsync("queries/RunReport", Question("2026-01-01", "2026-04-03", shop.Owner.Site)));

        var till = shop.Cloud.Pair.Till.Site;
        Assert.DoesNotContain("UnmatchedMoney", (await till.AskAsync(new ListReports())).Select(r => r.Name));
        var day = new DateOnly(2026, 12, 28);
        Assert.Equal("report.unknown", (await Assert.ThrowsAsync<CommandRefusedException>(() => till.AskAsync(new RunReport("UnmatchedMoney", [till.Site], day, day)))).Code);
    }

    /// <summary>Lets a sale be one of another site or day.</summary>
    private static Task MoveAsync(SettlementCloud shop, Guid sale, Guid site, string day = "2026-12-28") => shop.Cloud.Pair.Cloud.ExecuteAsOwnerAsync(
        $"SET session_replication_role = replica; UPDATE documents SET site_id = '{site}', business_date = '{day}' WHERE document_id = '{sale}'");

    private static object Question(string from, string to, params Guid[] sites) => new { name = "UnmatchedMoney", siteIds = sites, from, to };

    private static async Task<IReadOnlyList<string>> RowsAsync(SettlementCloud shop, params Guid[] sites)
    {
        var table = await shop.Owner.AskAsync("RunReport", Question("2026-12-01", "2027-01-31", sites));
        Assert.Equal(["SiteId", "BusinessDate", "PaymentMethod", "InvoiceNumber", "Reference", "NotReceived", "NotKnown"], table.GetProperty("columns").EnumerateArray().Select(c => Text(c, "name")));
        var rows = table.GetProperty("rows").EnumerateArray().Select(r => r.EnumerateArray().Select(v => v.GetString()).ToArray()).ToArray();
        Assert.All(rows, r => Assert.Equal("PaymentMethod.Card", r[2]));
        return [.. rows.Select(r => string.Join(' ', r.Where((_, i) => i != 2)))];
    }

    private static async Task<IEnumerable<string>> NightAsync(SettlementCloud shop, string date) =>
        (await shop.Owner.AskAsync("ReadMissingMoney", new { date })).EnumerateArray()
            .Select(s => $"{Text(s, "siteId")} {(Text(s, "method") == "Card" ? "" : "another method")}{s.GetProperty("payments").GetInt32()} {Text(s, "amount")}");

    private static string? Text(JsonElement element, string name) => element.GetProperty(name).GetString();
}
