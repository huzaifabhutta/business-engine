using System.Globalization;
using System.Text.Json;
using Engine.Contracts.Cash;
using Engine.Contracts.Reports;
using Engine.Storage.Tests;
using Engine.Storage.Tests.Sync;

namespace App.Cloud.Tests.Online;

public sealed class NightReportTests(PostgresServer server)
{
    private static readonly DateOnly Today = new(2026, 12, 28);

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_night_shows_what_the_reports_of_the_site_show()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        using var owner = await cloud.JoinAsync();
        var till = cloud.Pair.Till;
        await MixedWork.DoAsync(till);
        await cloud.Pair.SendAllAsync();

        var night = await owner.AskAsync("ReadNight", new { date = (string?)null });
        Assert.Equal("2026-12-28", night.GetProperty("date").GetString());
        var site = Assert.Single(night.GetProperty("sites").EnumerateArray());
        Assert.Equal(("Main site", "Complete", true), (site.GetProperty("name").GetString(), site.GetProperty("state").GetString(), site.GetProperty("isComplete").GetBoolean()));

        var sales = Assert.Single((await RunAsync("SalesSummary")).Rows);
        foreach (var (name, column) in new[] { ("sales", 2), ("returns", 3), ("discount", 4), ("tax", 6), ("total", 7) }) Assert.Equal(sales[column], Amount(site, name));
        Assert.True(Amount(site, "returns") < 0);
        Assert.Equal(await till.Site.Raw.ReadAsync<int>("SELECT COUNT(*) FROM documents WHERE kind = 'Sale'"), site.GetProperty("bills").GetInt32());

        Assert.Equal(
            (await RunAsync("Payments")).Rows.Select(r => $"{((string)r[0]!).Split('.')[1]} {r[3]:0.00}"),
            site.GetProperty("payments").EnumerateArray().Select(p => $"{p.GetProperty("method").GetString()} {Amount(p, "amount"):0.00}"));

        var cash = (await RunAsync("DailyClosing")).Rows;
        foreach (var (name, column) in new[] { ("paidOut", 7), ("expected", 8), ("counted", 9), ("difference", 10) }) Assert.Equal(cash.Sum(r => (decimal)r[column]!), Amount(site, name));
        Assert.True(Amount(site, "difference") != 0, "The sample must have a shortage, or this proves little.");

        Assert.Equal(
            (await RunAsync("Exceptions")).Rows.Select(r => $"{r[0]} {r[1]} {r[2]:0} {r[3]:0.00}"),
            site.GetProperty("exceptions").EnumerateArray().Select(e => $"{e.GetProperty("person").GetString()} {e.GetProperty("kind").GetString()} {e.GetProperty("count").GetInt32()} {Amount(e, "amount"):0.00}"));

        Task<ReportTable> RunAsync(string name) => till.Site.AskAsync(new RunReport(name, [till.Site.Site], Today, Today));
    }

    [Fact]
    public async Task Each_site_says_by_itself_why_its_day_is_not_final()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        using var owner = await cloud.JoinAsync();
        await cloud.AddSiteAsync(owner.Business, "Another site");
        var (pair, time) = (cloud.Pair, cloud.Time);
        using var connection = new Engine.Sync.CloudConnection(cloud.Node.Address, pair.Sender);
        var sender = SyncSenderTests.Sender(pair, connection);
        await pair.Till.SendAsync(new MoveCash(pair.Till.Site.Device, CashMoveKind.OpeningFloat, 1_000, null));
        await SyncSenderTests.SellAsync(pair);

        async Task<string> ReadAsync(DateOnly? date = null)
        {
            var sites = (await owner.AskAsync("ReadNight", new { date = date ?? Today })).GetProperty("sites").EnumerateArray().ToArray();
            Assert.Equal(["Another site", "Main site"], sites.Select(s => s.GetProperty("name").GetString()));
            Assert.Equal("NeverSent", sites[0].GetProperty("state").GetString());
            return sites[1].GetProperty("state").GetString()!;
        }

        await sender.SendAllAsync(sayHello: true, Cancel);
        Assert.Equal("DayOpen", await ReadAsync());
        time.Now += TimeSpan.FromMinutes(11);
        Assert.Equal("Silent", await ReadAsync());

        // The next morning, first without and then with the site.
        time.Now += TimeSpan.FromHours(15);
        Assert.Equal("Silent", await ReadAsync());
        await sender.SendAllAsync(sayHello: true, Cancel);
        Assert.Equal("NotClosed", await ReadAsync());
        Assert.Equal("Complete", await ReadAsync(Today.AddDays(-1)));

        var open = await pair.Till.Site.AskAsync(new ReadOpenDay());
        await pair.Till.SendAsync(new CloseDay(Today, [.. open.Holders.Select(h => new CashCount(h.HolderId, 100))]));
        Assert.Equal("NotClosed", await ReadAsync());
        await sender.SendAllAsync(sayHello: false, Cancel);
        Assert.Equal("Complete", await ReadAsync());

        await pair.Cloud.TamperAsync("document_payments", "DELETE FROM document_payments");
        await sender.CompareIfDueAsync(Cancel);
        Assert.Equal("Differences", await ReadAsync());
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public async Task The_night_of_ten_busy_sites_opens_within_two_seconds()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        using var owner = await cloud.JoinAsync();
        await SyncSenderTests.SellAsync(cloud.Pair);
        await cloud.Pair.SendAllAsync();
        var sites = new List<Guid> { owner.Site };
        for (var i = 2; i <= 10; i++)
        {
            sites.Add(await cloud.AddSiteAsync(owner.Business, $"Site {i}"));
            await CloudNode.AllowAsync(SyncSenderTests.Options(cloud.Pair), owner.Business, sites[^1], Cancel);
        }

        // 500 bills a day at each site, for 20 days.
        await cloud.Pair.Cloud.ExecuteAsOwnerAsync(
            $$"""
            SET row_security = off;
            SET session_replication_role = replica;
            CREATE TEMP TABLE copies AS
              SELECT gen_random_uuid() AS id, s.site, n, to_char(date '2026-12-29' - (1 + n / 500), 'YYYY-MM-DD') AS day
              FROM unnest(ARRAY['{{string.Join("','", sites)}}']::uuid[]) AS s(site), generate_series(0, 9999) AS n;
            INSERT INTO documents SELECT c.id, d.business_id, c.site, d.kind, NULL, NULL, d.operator_id, 'X-' || c.n, d.completed_at, c.day, d.header_json, d.is_test_mode,
                d.discount_basis, d.language, d.labels_json, d.discount_paisa, d.net_paisa, d.tax_paisa
              FROM copies c, (SELECT * FROM documents LIMIT 1) d;
            INSERT INTO document_lines SELECT c.id, l.position, l.business_id, gen_random_uuid(), NULL, l.item_id, l.variant_id, l.stock_tag, l.name, l.quantity_thousandths,
                l.unit_price_paisa, l.price_basis, l.discount_paisa, l.net_paisa, l.tax_paisa, l.tax_category, l.tax_rate_hundredths
              FROM copies c, (SELECT * FROM document_lines) l;
            INSERT INTO document_payments SELECT c.id, p.position, p.business_id, p.method, p.amount_paisa, p.reference FROM copies c, (SELECT * FROM document_payments) p;
            ANALYZE;
            """);

        _ = await owner.AskAsync("ReadNight", new { date = "2026-12-27" });
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var night = await owner.AskAsync("ReadNight", new { date = "2026-12-28" });
        watch.Stop();

        Assert.Equal(5_001, night.GetProperty("sites").EnumerateArray().Sum(s => s.GetProperty("bills").GetInt32()));
        TestContext.Current.SendDiagnosticMessage($"The night of 10 sites took {watch.ElapsedMilliseconds} ms.");
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(2), $"It took {watch.ElapsedMilliseconds} ms.");
    }

    private static decimal Amount(JsonElement of, string name) => decimal.Parse(of.GetProperty(name).GetString()!, CultureInfo.InvariantCulture);
}
