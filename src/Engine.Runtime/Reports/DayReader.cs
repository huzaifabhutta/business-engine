using Engine.Contracts.Reports;
using Engine.Contracts.Sales;
using Engine.Runtime.Modules;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Reports;

/// <summary>Adds up a day and the same weekday before it. It counts the same records in the same way as the sales summary.</summary>
internal static class DayReader
{
    private const int Week = 7;

    /// <summary>Reads a day at one site.</summary>
    /// <param name="businessId">The business.</param>
    /// <param name="site">The site and its settings.</param>
    /// <param name="date">The business day.</param>
    /// <param name="time">The time, or when the last records of the site arrived.</param>
    /// <param name="transaction">The records.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The figures.</returns>
    public static async Task<Dashboard> ReadAsync(
        Guid businessId, SettingsOfSite site, DateOnly date, DateTimeOffset time, IEngineTransaction transaction, CancellationToken cancel)
    {
        var rule = site.Settings.ToBusinessDay();
        var before = date.AddDays(-Week);
        DateTimeOffset? until = time < rule.EndOf(date) ? TimeZoneInfo.ConvertTime(time, rule.TimeZone) : null;
        var sales = await ReadDayAsync(date).ConfigureAwait(false);
        var earlier = await ReadDayAsync(before).ConfigureAwait(false);

        // By the clock on the wall. Whoever compares two evenings looks at that, also when summer time began in between.
        var sameTime = until?.DateTime - new TimeSpan(Week, 0, 0, 0);
        var untilThen = earlier.Where(s => sameTime is not { } limit || s.CompletedAt.DateTime <= limit).ToArray();
        return new Dashboard(date, until, before, AddUp(sales), earlier.Count > 0 ? AddUp(untilThen) : null, CountHours(sales, earlier));

        async Task<IReadOnlyList<SaleRecord>> ReadDayAsync(DateOnly day)
        {
            var request = new ReportRequest(businessId, [site.SiteId], day, day);
            var reader = new LimitedReportReader(transaction.Reports, request, new NoTables(), site.Settings);
            return await reader.ReadSalesAsync(request, cancel).ToListAsync(cancel).ConfigureAwait(false);
        }
    }

    private static DashboardDay AddUp(IReadOnlyCollection<SaleRecord> sales) => new(
        sales.Sum(s => s.Net), sales.Sum(s => s.Visits), sales.Sum(s => s.Lines.Sum(l => l.Discount)),
        sales.Where(s => s.Kind == DocumentKind.CreditNote).Sum(s => s.Total));

    private static IReadOnlyList<DashboardHour> CountHours(IReadOnlyList<SaleRecord> sales, IReadOnlyList<SaleRecord> earlier)
    {
        var (now, before) = (ByPosition(sales), ByPosition(earlier));
        int[] positions = [.. now.Keys, .. before.Keys];
        if (positions.Length == 0) return [];

        // An hour without any sale is shown too, so that a chart has no hidden gap.
        return
        [
            .. Enumerable.Range(positions.Min(), positions.Max() - positions.Min() + 1)
                .Select(p => new DashboardHour(p % 24, now.GetValueOrDefault(p), before.GetValueOrDefault(p))),
        ];
    }

    private static Dictionary<int, decimal> ByPosition(IEnumerable<SaleRecord> sales) =>
        sales.GroupBy(SalesByHourReport.PositionOf).ToDictionary(g => g.Key, g => g.Sum(s => s.Net));
}
