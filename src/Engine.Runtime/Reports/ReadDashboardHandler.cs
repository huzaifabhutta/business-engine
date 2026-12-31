using Engine.Contracts.Reports;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Runtime.Modules;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Reports;

/// <summary>Answers <see cref="ReadDashboard"/>. It counts the same records in the same way as the sales summary.</summary>
public sealed class ReadDashboardHandler : QueryHandler<ReadDashboard, Dashboard>
{
    private const int Week = 7;

    /// <inheritdoc/>
    public override string Permission => EnginePermissions.ViewReports;

    /// <inheritdoc/>
    protected override async Task<Dashboard> HandleAsync(ReadDashboard query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var rule = moment.Settings.ToBusinessDay();
        var date = query.Date ?? await transaction.Closings.FindFirstOpenDateAsync(cancel).ConfigureAwait(false) ?? moment.BusinessDate;
        var before = date.AddDays(-Week);
        DateTimeOffset? until = moment.Time < rule.EndOf(date) ? TimeZoneInfo.ConvertTime(moment.Time, rule.TimeZone) : null;
        var sales = await ReadAsync(date).ConfigureAwait(false);
        var earlier = await ReadAsync(before).ConfigureAwait(false);

        // By the clock on the wall. Whoever compares two evenings looks at that, also when summer time began in between.
        var sameTime = until?.DateTime - new TimeSpan(Week, 0, 0, 0);
        var untilThen = earlier.Where(s => sameTime is not { } time || s.CompletedAt.DateTime <= time).ToArray();
        return new Dashboard(date, until, before, AddUp(sales), earlier.Count > 0 ? AddUp(untilThen) : null, CountHours(sales, earlier));

        async Task<IReadOnlyList<SaleRecord>> ReadAsync(DateOnly day)
        {
            var request = new ReportRequest(moment.Context.BusinessId, [moment.Context.SiteId], day, day);
            var reader = new LimitedReportReader(transaction.Reports, request, new NoTables(), moment.Settings);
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
