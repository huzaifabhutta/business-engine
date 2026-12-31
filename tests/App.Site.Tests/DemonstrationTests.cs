using App.DemoKit;
using App.Site.Demonstration;
using Demo.Restaurant;
using Engine.Contracts.Cash;
using Engine.Contracts.Devices;
using Engine.Contracts.Findings;
using Engine.Contracts.Health;
using Engine.Contracts.Orders;
using Engine.Contracts.Queries;
using Engine.Contracts.Reports;
using Engine.Contracts.Sales;
using Engine.Core.Taxes;
using Modules.Restaurant.Kitchen;

namespace App.Site.Tests;

[Trait("Speed", "Slow")]
public sealed class DemonstrationTests(EightWeeks weeks) : IClassFixture<EightWeeks>, IDisposable
{
    // Eight weeks are made once for all tests that need them.
    private const int Few = 2;

    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("engine-demo");

    private readonly DemoClock _clock = new(EightWeeks.Evening);

    [Fact]
    public async Task One_command_makes_eight_weeks_of_sales_whose_reports_agree_and_a_busy_hall()
    {
        var (node, site) = (weeks.Node, weeks.Site);
        var (first, today) = (new DateOnly(2026, 11, 2), new DateOnly(2026, 12, 28));
        var sales = await RunAsync(node, site, "SalesSummary", first, today);
        Assert.Equal(57, sales.Rows.Count);
        Assert.All(sales.Rows, day => Assert.True((decimal)day[3]! > 10_000));
        foreach (var other in new[] { "Payments", "Tax", "SalesByHour", "restaurant.sales-by-table", "restaurant.sales-by-waiter", "restaurant.sales-by-dish" })
            Assert.Equal(Sum(sales, "Total"), Sum(await RunAsync(node, site, other, first, today), "Total"));

        // Every day was closed, and the cash is right or a little short. Something also went wrong now and then.
        var cash = await RunAsync(node, site, "DailyClosing", first, today.AddDays(-1));
        Assert.Equal(56, cash.Rows.Count);
        Assert.All(cash.Rows, day => Assert.InRange((decimal)day[^1]!, -400, 0));
        Assert.Contains(cash.Rows, day => (decimal)day[^1]! == 0);
        Assert.Contains(cash.Rows, day => (decimal)day[^1]! < 0);
        var exceptions = (await RunAsync(node, site, "Exceptions", first, today)).Rows.Select(r => (string)r[1]!).ToHashSet();
        Assert.Superset(new HashSet<string> { "Return", "Cancellation", "DuplicateReceipt" }, exceptions);

        // The invented weeks end with a backup, so the first screen does not begin with a warning.
        Assert.Empty((await AskAsync(node, site, new ReadHealth())).Warnings);
        Assert.Single(node.Backups!.List());

        // No kitchen screen is full of orders from days ago.
        foreach (var place in await AskAsync(node, site, new ListPlaces()))
            Assert.All((await AskAsync(node, site, new ListKitchenTickets(place.PlaceId))).Where(t => t.DoneAt is null), t => Assert.True(EightWeeks.Evening - t.SentAt < TimeSpan.FromMinutes(45)));

        // Guests are used to whole rupees.
        Assert.All(await AskAsync(node, site, new ListSales(null)), bill => Assert.Equal(decimal.Floor(bill.Total), bill.Total));
        Assert.InRange((await AskAsync(node, site, new ListOpenOrders())).Count, 7, 22);
        Assert.Equal(today, (await AskAsync(node, site, new ReadOpenDay())).BusinessDate);
        Assert.Equal(OperatingMode.Test, new DemoRestaurant(weeks.Clock).Settings.Mode);

        // A new browser is let in without anyone's help, and may take payments.
        using var stop = new CancellationTokenSource();
        var welcome = DemoMaker.WelcomeDevicesAsync(node, site, stop.Token);
        using var browser = new Screen(node.Address, site.BusinessId, site.SiteId);
        await browser.SendAsync(new RequestDevice("Tablet", browser.Key));
        DeviceInfo? device = null;
        for (var i = 0; i < 50 && device?.State != DeviceState.Approved; i++)
        {
            await Task.Delay(100, TestContext.Current.CancellationToken);
            device = (await AskAsync(node, site, new ListDevices())).Single(d => d.DeviceId == browser.Device);
        }

        Assert.Equal((DeviceState.Approved, "2"), (device!.State, device.StationCode));
        await stop.CancelAsync();
        await welcome;
    }

    /// <summary>Everything that can be said is there, except that less was sold, and people with other exceptions.</summary>
    [Fact]
    public async Task The_eight_weeks_show_each_kind_of_sentence_with_the_figure_of_the_report_that_it_opens()
    {
        var list = await AskAsync(weeks.Node, weeks.Site, new ReadFindings(weeks.Site.SiteId, 4, null));
        Assert.Equal((new DateOnly(2026, 11, 30), new DateOnly(2026, 12, 27), true, PeriodComparison.Compared), (list.From, list.To, list.IsComplete, list.Comparison));
        Assert.Superset(
            new HashSet<string>
            {
                "SalesRose", "ItemRose Malai Boti", "ItemFell White Karahi, Half", "ItemFell White Karahi, Full", "BusiestTime", "QuietDay Monday", "TimeRose", "TimeFell",
                "Often.DuplicateReceipt Nadia", "restaurant.kitchen-slower Main kitchen", "restaurant.kitchen-faster Bar", "restaurant.kitchen-slowest Main kitchen",
                "restaurant.dish-hardly-sold Egg Fried Rice", "restaurant.often-cancelled Adeel", "restaurant.earns-most", "restaurant.earns-little Mutton Karahi, Full",
                "restaurant.below-cost Kulfa Falooda",
            },
            list.Findings.SelectMany(f => new[] { f.Name, $"{f.Name} {f.Subject}" }).ToHashSet());
        foreach (var finding in list.Findings) Assert.Equal((finding.Name, finding.Value), (finding.Name, await ReadFigureAsync(finding, list.From, list.To)));

        // The last week can be compared with the one before too.
        Assert.Equal(PeriodComparison.Compared, (await AskAsync(weeks.Node, weeks.Site, new ReadFindings(weeks.Site.SiteId, 1, null))).Comparison);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(6)]
    [InlineData(15)]
    public async Task It_can_start_at_any_hour_goes_on_the_same_day_and_begins_again_on_another(int hour)
    {
        _clock.Now = new DateTimeOffset(2026, 12, 28, hour, 10, 0, TimeSpan.FromHours(5));
        var site = await DemoMaker.PrepareAsync(Options, _ => { }, Few, TestContext.Current.CancellationToken);
        await using (var node = await SiteNode.StartAsync(Options, TestContext.Current.CancellationToken))
        {
            Assert.InRange((await AskAsync(node, site, new ListOpenOrders())).Count, 7, 22);

            // After midnight it is still the evening of the day before, with all its bills.
            Assert.Equal(site.Today, (await AskAsync(node, site, new ReadOpenDay())).BusinessDate);
            Assert.Equal(hour != 6, (await AskAsync(node, site, new ListSales(null))).Count > 0);
        }

        _clock.Now += TimeSpan.FromHours(3);
        Assert.Equal(site, await DemoMaker.PrepareAsync(Options, _ => { }, Few, TestContext.Current.CancellationToken));
        _clock.Now += TimeSpan.FromDays(1);
        Assert.NotEqual(site.BusinessId, (await DemoMaker.PrepareAsync(Options, _ => { }, Few, TestContext.Current.CancellationToken)).BusinessId);
    }

    [Fact]
    public async Task A_folder_with_anything_else_in_it_is_never_emptied()
    {
        var file = Path.Combine(_folder.FullName, "site.db");
        await File.WriteAllTextAsync(file, "A real restaurant", TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<IOException>(() => DemoMaker.PrepareAsync(Options, _ => { }, Few, TestContext.Current.CancellationToken));
        Assert.Equal("A real restaurant", await File.ReadAllTextAsync(file, TestContext.Current.CancellationToken));
    }

    [Fact]
    public void The_demonstration_has_a_folder_of_its_own()
    {
        var demo = SiteNodeOptions.Read(["--demo"])!;
        Assert.True(demo.IsDemonstration);
        Assert.NotEqual(SiteNodeOptions.Read([])!.DataFolder, demo.DataFolder);
        Assert.Equal(("/tmp/x", "http://0.0.0.0:5080"), (
            SiteNodeOptions.Read(["--data", "/tmp/x", "--demo"])!.DataFolder, SiteNodeOptions.Read(["--demo", "--address", "http://0.0.0.0:5080"])!.Address));
    }

    public void Dispose() => _folder.Delete(recursive: true);

    private SiteNodeOptions Options => new(_folder.FullName) { Address = "http://127.0.0.1:0", Time = _clock };

    private async Task<decimal> ReadFigureAsync(Finding finding, DateOnly from, DateOnly to)
    {
        // The pages show the report by dish in the place of the one by item.
        var report = await RunAsync(weeks.Node, weeks.Site, finding.Report == "SalesByItem" ? "restaurant.sales-by-dish" : finding.Report, from, to);
        var columns = report.Columns.Select(c => c.Name).ToList();
        decimal Sum(string column, Func<IReadOnlyList<object?>, bool> isMeant) => report.Rows.Where(isMeant).Sum(r => (decimal)r[columns.IndexOf(column)]!);
        bool IsSubject(IReadOnlyList<object?> row) => (string)row[0]! == finding.Subject;
        bool IsDish(IReadOnlyList<object?> row) => (string)row[columns.IndexOf("Item")]! == finding.Subject;
        bool IsThen(IReadOnlyList<object?> row) => finding.Subject!.Split(' ') is [var day, var hour] && (string)row[0]! == day && int.Parse(((string)row[1]!)[..2], null) / 2 * 2 == int.Parse(hour, null);
        return finding.Name switch
        {
            "SalesRose" => Sum("Total", _ => true),
            "ItemRose" or "ItemFell" or "restaurant.dish-hardly-sold" => Sum("OnBills", IsDish),
            "BusiestTime" => Sum("Total", IsThen),
            "TimeRose" or "TimeFell" => Sum("Bills", IsThen),
            "QuietDay" => Sum("Total", IsSubject),
            "Often.DuplicateReceipt" => Sum("Count", r => IsSubject(r) && (string)r[1]! == "DuplicateReceipt"),

            // This report has the ID of each waiter, and the pages show the name.
            "restaurant.often-cancelled" => report.Rows.Max(r => (decimal)r[columns.IndexOf("CancelledOrders")]!),
            "restaurant.earns-little" => Sum("CostPercent", IsDish),
            "restaurant.earns-most" or "restaurant.below-cost" => Sum("Profit", IsDish),
            _ => Sum("Usually", IsSubject),
        };
    }

    private static Task<TResult> AskAsync<TResult>(SiteNode node, DemoSite site, IQuery<TResult> query) =>
        node.Queries.AskAsync(query, new QueryContext(site.BusinessId, site.SiteId, site.CounterId, site.OwnerId), TestContext.Current.CancellationToken);

    private static Task<ReportTable> RunAsync(SiteNode node, DemoSite site, string name, DateOnly from, DateOnly to) =>
        AskAsync(node, site, new RunReport(name, [site.SiteId], from, to));

    private static decimal Sum(ReportTable report, string column)
    {
        var index = report.Columns.Select(c => c.Name).ToList().IndexOf(column);
        return report.Rows.Sum(r => (decimal)r[index]!);
    }
}
