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
        foreach (var (name, column) in new[] { ("sales", 3), ("returns", 4), ("discount", 5), ("tax", 7), ("total", 8) }) Assert.Equal(sales[column], Amount(site, name));
        Assert.Equal(sales[2], (decimal)site.GetProperty("bills").GetInt32());
        Assert.True(Amount(site, "returns") < 0);
        Assert.Equal(await till.Site.Raw.ReadAsync<int>("SELECT COUNT(*) FROM documents WHERE kind = 'Sale'"), site.GetProperty("bills").GetInt32());

        Assert.Equal(
            (await RunAsync("Payments")).Rows.Select(r => $"{((string)r[0]!).Split('.')[1]} {r[3]:0.00}"),
            site.GetProperty("payments").EnumerateArray().Select(p => $"{p.GetProperty("method").GetString()} {Amount(p, "amount"):0.00}"));

        var cash = (await RunAsync("DailyClosing")).Rows;
        foreach (var (name, column) in new[] { ("paidOut", 7), ("expected", 9), ("counted", 10), ("difference", 11) }) Assert.Equal(cash.Sum(r => (decimal)r[column]!), Amount(site, name));
        Assert.True(Amount(site, "difference") != 0, "The sample must have a shortage, or this proves little.");

        Assert.Equal(
            (await RunAsync("Exceptions")).Rows.Select(r => $"{r[0]} {r[1]} {r[2]:0} {r[3]:0.00} {r[4]}"),
            site.GetProperty("exceptions").EnumerateArray().Select(e => $"{e.GetProperty("person").GetString()} {e.GetProperty("kind").GetString()} {e.GetProperty("count").GetInt32()} {Amount(e, "amount"):0.00} {e.GetProperty("approver").GetString()}"));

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
    public async Task The_last_whole_week_ends_on_the_last_sunday_that_is_over()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        using var owner = await cloud.JoinAsync();

        // It is Monday the 28th. The day of a restaurant ends at five in the morning.
        foreach (var (local, sunday) in new[]
        {
            (new DateTime(2026, 12, 28, 15, 1, 0), "2026-12-27"), (new DateTime(2027, 1, 3, 23, 0, 0), "2026-12-27"),
            (new DateTime(2027, 1, 4, 4, 59, 0), "2026-12-27"), (new DateTime(2027, 1, 4, 5, 0, 0), "2027-01-03"),
        })
        {
            cloud.Time.Now = new DateTimeOffset(local, TimeSpan.FromHours(5));
            var night = await owner.AskAsync("ReadNight", new { date = Today });
            Assert.Equal(sunday, night.GetProperty("sites")[0].GetProperty("lastSunday").GetString());
        }
    }

    [Fact]
    public async Task Findings_end_with_the_last_day_that_arrived_and_say_if_a_chosen_day_did_not()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        using var owner = await cloud.JoinAsync();
        var pair = cloud.Pair;
        using var connection = new Engine.Sync.CloudConnection(cloud.Node.Address, pair.Sender);
        var sender = SyncSenderTests.Sender(pair, connection);
        await cloud.AddSiteAsync(owner.Business, "Another site");
        var other = (await owner.AskAsync("ReadNight", new { date = Today })).GetProperty("sites")[0];
        Assert.Equal("Another site", other.GetProperty("name").GetString());
        Assert.Equal("2026-12-27 False", await ReadAsync(site: other.GetProperty("siteId").GetGuid()));
        await SyncSenderTests.SellAsync(pair);
        await sender.SendAllAsync(sayHello: true, Cancel);
        Assert.Equal("2026-12-27 True", await ReadAsync());

        // On the next day, the evening before is missing until the site is heard again.
        cloud.Time.Now += TimeSpan.FromHours(24);
        Assert.Equal("2026-12-27 True", await ReadAsync());
        Assert.Equal("2026-12-28 False", await ReadAsync(Today));
        await sender.SendAllAsync(sayHello: true, Cancel);
        Assert.Equal("2026-12-28 True", await ReadAsync());

        async Task<string> ReadAsync(DateOnly? to = null, Guid? site = null)
        {
            var list = await owner.AskAsync("ReadFindings", new { siteId = site ?? pair.Till.Site.Site, weeks = 1, to });
            return $"{list.GetProperty("to").GetString()} {list.GetProperty("isComplete").GetBoolean()}";
        }
    }

    private static decimal Amount(JsonElement of, string name) => decimal.Parse(of.GetProperty(name).GetString()!, CultureInfo.InvariantCulture);
}
