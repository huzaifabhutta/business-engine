using System.Diagnostics;
using Engine.Contracts.Cash;
using Engine.Contracts.Reports;
using Engine.Contracts.Sales;
using Engine.Storage.Tests.Sales;

namespace Engine.Storage.Tests.Hard;

/// <summary>30 days with 2,000 sales each, on the database of a site.</summary>
[Collection(nameof(SaleSpeedTests))]
public sealed class ReportSpeedTests(PostgresServer server)
{
    private static readonly History Month = new(new DateOnly(2026, 11, 28), 30, 2_000);

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Speed", "Measured")]
    public async Task Sales_stay_fast_during_a_30_day_report_and_the_closing_and_report_are_fast_too()
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Sqlite, server);
        await Month.FillAsync(till.Site.Raw, till.Site.Business, till.Site.Site);
        await Month.FillEntriesAsync(till.Site.Raw, till.Site.Business, till.Site.Site, till.Small.ItemId);

        var (closing, closed) = await MeasureAsync(() => till.SendAsync(new CloseDay(Month.Last, [new(till.Site.Site, 1_392_000)])));
        Assert.Equal(0, Assert.Single(closed.Holders).Difference);
        var (report, table) = await MeasureAsync(() => till.Site.AskAsync(Report(till, "SalesByItem")));
        Assert.Equal(60_000 * 696m, table.Rows.Sum(r => (decimal)r[6]!));
        var slowest = 0.0;
        foreach (var name in new[] { "DailyClosing", "SalesSummary", "SalesByHour", "Payments", "Tax", "Exceptions", "Stock" })
            slowest = Math.Max(slowest, (await MeasureAsync(() => till.Site.AskAsync(Report(till, name)))).Seconds);

        // Reports run without a break, on another thread, while the sales are made.
        using var stop = new CancellationTokenSource();
        var reports = 0;
        var busy = Task.Run(async () =>
        {
            for (; !stop.IsCancellationRequested; reports++) await till.Site.AskAsync(Report(till, "SalesByItem"));
        }, CancellationToken.None);
        var sales = new List<double>();
        while (sales.Count < 300 || reports < 2)
            sales.Add((await MeasureAsync(() => till.SendAsync(new CompleteSale(till.Example(Till.Pay(PaymentMethod.Cash, 2_204)))))).Seconds * 1000);
        await stop.CancelAsync();
        await busy;

        var (p95, worst) = (sales.Order().ElementAt((int)(sales.Count * 0.95)), sales.Max());
        TestContext.Current.SendDiagnosticMessage(
            $"Closing {closing:0.00} s, sales by item {report:0.00} s, slowest other report {slowest:0.00} s. "
            + $"During {reports} reports, 95% of {sales.Count} sales within {p95:0.0} ms, slowest {worst:0.0} ms");
        Assert.True(closing < 3, $"The closing took {closing} s.");
        Assert.True(Math.Max(report, slowest) < 5, $"The slowest report took {Math.Max(report, slowest)} s.");
        Assert.True(p95 < 200, $"95% of sales took {p95} ms or less.");
    }

    [Fact]
    [Trait("Speed", "Slow")]
    [Trait("Speed", "Measured")]
    public async Task The_dashboard_is_there_at_once_with_a_year_of_sales()
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Sqlite, server);
        var year = new History(new DateOnly(2025, 12, 29), 365, 200);
        await year.FillAsync(till.Site.Raw, till.Site.Business, till.Site.Site);
        await year.FillEntriesAsync(till.Site.Raw, till.Site.Business, till.Site.Site, till.Small.ItemId);

        // What its page asks for. The last day is open, and nobody closed anything before the first question.
        var slowest = 0.0;
        var (seconds, day) = await MeasureAsync(() => till.Site.AskAsync(new ReadDashboard(year.Last)));
        foreach (var name in new[] { "SalesByItem", "Payments", "DailyClosing" })
            slowest = Math.Max(slowest, (await MeasureAsync(() => till.Site.AskAsync(new RunReport(name, [till.Site.Site], year.Last, year.Last)))).Seconds);
        TestContext.Current.SendDiagnosticMessage($"{year.Sales} sales: the dashboard {seconds:0.00} s, the slowest report beside it {slowest:0.00} s");
        Assert.Equal((200, 200), (day.Now.Bills, day.Before!.Bills));
        Assert.True(Math.Max(seconds, slowest) < 0.5, $"The dashboard took {seconds} s, a report beside it {slowest} s.");
    }

    private static RunReport Report(Till till, string name) => new(name, [till.Site.Site], Month.First, Month.Last);

    private static async Task<(double Seconds, T Result)> MeasureAsync<T>(Func<Task<T>> work)
    {
        var start = Stopwatch.GetTimestamp();
        var result = await work();
        return (Stopwatch.GetElapsedTime(start).TotalSeconds, result);
    }
}
