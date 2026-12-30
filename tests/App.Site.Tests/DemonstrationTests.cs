using App.Site.Demonstration;
using Engine.Contracts.Cash;
using Engine.Contracts.Devices;
using Engine.Contracts.Health;
using Engine.Contracts.Orders;
using Engine.Contracts.Queries;
using Engine.Contracts.Reports;
using Engine.Contracts.Sales;
using Engine.Core.Taxes;
using Demo = App.Site.Demonstration.Demonstration;

namespace App.Site.Tests;

[Trait("Speed", "Slow")]
public sealed class DemonstrationTests : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("engine-demo");

    // Nine in the evening in Lahore, when the hall is busy.
    private readonly DemoClock _clock = new(new DateTimeOffset(2026, 12, 28, 21, 0, 0, TimeSpan.FromHours(5)));

    [Fact]
    public async Task One_command_makes_two_weeks_of_sales_whose_reports_agree_and_a_busy_hall()
    {
        var site = await Demo.PrepareAsync(Options, _ => { }, TestContext.Current.CancellationToken);
        await using var node = await SiteNode.StartAsync(Options, TestContext.Current.CancellationToken);

        var (first, today) = (new DateOnly(2026, 12, 14), new DateOnly(2026, 12, 28));
        var sales = await RunAsync(node, site, "SalesSummary", first, today);
        Assert.Equal(15, sales.Rows.Count);
        Assert.All(sales.Rows, day => Assert.True((decimal)day[2]! > 10_000));
        foreach (var other in new[] { "Payments", "Tax", "SalesByHour", "restaurant.sales-by-table", "restaurant.sales-by-waiter", "restaurant.sales-by-dish" })
            Assert.Equal(Sum(sales, "Total"), Sum(await RunAsync(node, site, other, first, today), "Total"));

        // Every day was closed, and the cash is right or a little short. Something also went wrong now and then.
        var cash = await RunAsync(node, site, "DailyClosing", first, today.AddDays(-1));
        Assert.Equal(14, cash.Rows.Count);
        Assert.All(cash.Rows, day => Assert.InRange((decimal)day[^1]!, -400, 0));
        Assert.Contains(cash.Rows, day => (decimal)day[^1]! == 0);
        Assert.Contains(cash.Rows, day => (decimal)day[^1]! < 0);
        var exceptions = (await RunAsync(node, site, "Exceptions", first, today)).Rows.Select(r => (string)r[1]!).ToHashSet();
        Assert.Superset(new HashSet<string> { "Return", "Cancellation", "DuplicateReceipt" }, exceptions);

        // The invented weeks end with a backup, so the first screen does not begin with a warning.
        Assert.Empty((await AskAsync(node, site, new ReadHealth())).Warnings);

        // Guests are used to whole rupees.
        Assert.All(await AskAsync(node, site, new ListSales(null)), bill => Assert.Equal(decimal.Floor(bill.Total), bill.Total));
        Assert.InRange((await AskAsync(node, site, new ListOpenOrders())).Count, 7, 22);
        Assert.Equal(today, (await AskAsync(node, site, new ReadOpenDay())).BusinessDate);
        Assert.Equal(OperatingMode.Test, new DemoRestaurant(node, _clock).Settings.Mode);

        // A new browser is let in without anyone's help, and may take payments.
        using var stop = new CancellationTokenSource();
        var welcome = Demo.WelcomeDevicesAsync(node, site, stop.Token);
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

    [Theory]
    [InlineData(1)]
    [InlineData(6)]
    [InlineData(15)]
    public async Task It_can_start_at_any_hour_goes_on_the_same_day_and_begins_again_on_another(int hour)
    {
        _clock.Now = new DateTimeOffset(2026, 12, 28, hour, 10, 0, TimeSpan.FromHours(5));
        var site = await Demo.PrepareAsync(Options, _ => { }, TestContext.Current.CancellationToken);
        await using (var node = await SiteNode.StartAsync(Options, TestContext.Current.CancellationToken))
        {
            Assert.InRange((await AskAsync(node, site, new ListOpenOrders())).Count, 7, 22);

            // After midnight it is still the evening of the day before, with all its bills.
            Assert.Equal(site.Today, (await AskAsync(node, site, new ReadOpenDay())).BusinessDate);
            Assert.Equal(hour != 6, (await AskAsync(node, site, new ListSales(null))).Count > 0);
        }

        _clock.Now += TimeSpan.FromHours(3);
        Assert.Equal(site, await Demo.PrepareAsync(Options, _ => { }, TestContext.Current.CancellationToken));
        _clock.Now += TimeSpan.FromDays(1);
        Assert.NotEqual(site.BusinessId, (await Demo.PrepareAsync(Options, _ => { }, TestContext.Current.CancellationToken)).BusinessId);
    }

    [Fact]
    public async Task A_folder_with_anything_else_in_it_is_never_emptied()
    {
        var file = Path.Combine(_folder.FullName, "site.db");
        await File.WriteAllTextAsync(file, "A real restaurant", TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<IOException>(() => Demo.PrepareAsync(Options, _ => { }, TestContext.Current.CancellationToken));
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
