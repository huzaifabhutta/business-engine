using Engine.Contracts.Findings;
using Engine.Contracts.Reports;
using Engine.Contracts.Security;

namespace Engine.Runtime.Findings;

/// <summary>
/// The best time of the week, a weekday that is much quieter than the others, and times that changed clearly. A time is two hours long and
/// written like "Friday 20", because single hours have too few sales to compare.
/// </summary>
public sealed class HourFindings : IFindingSource
{
    private const int MostOfEach = 2;
    private const string Report = "SalesByHour";

    /// <inheritdoc/>
    public string RequiredPermission => EnginePermissions.ViewReports;

    /// <inheritdoc/>
    public Task<IReadOnlyList<Finding>> FindAsync(FindingBasis basis, IReportReader reader, CancellationToken cancel)
    {
        var times = Join(basis.Figures);
        var found = new List<Finding>();
        if (times.Count > 1 && times.MaxBy(t => t.Value.Total) is var best)
            found.Add(new Finding("BusiestTime", FindingTone.Good, NameOf(best.Key), ColumnKind.Money, best.Value.Total, null, Report));
        if (FindQuietDay(basis.Figures) is { } quiet) found.Add(quiet);
        if (basis.EarlierFigures is { } earlier) found.AddRange(Compare(times, Join(earlier)));
        return Task.FromResult<IReadOnlyList<Finding>>(found);
    }

    /// <summary>A weekday that brings at most six tenths of what the other days bring on average.</summary>
    private static Finding? FindQuietDay(PeriodFigures figures)
    {
        var days = figures.Hours.GroupBy(h => h.Weekday).Select(d => (Weekday: d.Key, Total: d.Sum(h => h.Total), Bills: d.Sum(h => h.Bills))).OrderBy(d => d.Total).ToArray();
        if (days.Length < 3) return null;
        var others = decimal.Round(days.Skip(1).Average(d => d.Total), 2, MidpointRounding.AwayFromZero);
        return days[0].Total * 10 <= others * 6 && Yardstick.IsClearlyDifferent(days.Skip(1).Sum(d => d.Bills) / (days.Length - 1), days[0].Bills)
            ? new Finding("QuietDay", FindingTone.Notice, days[0].Weekday.ToString(), ColumnKind.Money, days[0].Total, others, Report)
            : null;
    }

    private static IEnumerable<Finding> Compare(
        Dictionary<(DayOfWeek Weekday, int Hour), (int Bills, decimal Total)> now, Dictionary<(DayOfWeek Weekday, int Hour), (int Bills, decimal Total)> before)
    {
        var changes = now.Keys.Union(before.Keys).Select(t => (Time: t, Now: now.GetValueOrDefault(t).Bills, Before: before.GetValueOrDefault(t).Bills))
            .Where(c => Yardstick.IsClearlyDifferent(c.Before, c.Now))
            .OrderByDescending(c => Math.Abs(c.Now - c.Before)).ThenBy(c => c.Time).ToArray();
        return
        [
            .. changes.Where(c => c.Now > c.Before).Take(MostOfEach).Select(c => new Finding("TimeRose", FindingTone.Good, NameOf(c.Time), ColumnKind.Quantity, c.Now, c.Before, Report)),
            .. changes.Where(c => c.Now < c.Before).Take(MostOfEach).Select(c => new Finding("TimeFell", FindingTone.Bad, NameOf(c.Time), ColumnKind.Quantity, c.Now, c.Before, Report)),
        ];
    }

    private static Dictionary<(DayOfWeek Weekday, int Hour), (int Bills, decimal Total)> Join(PeriodFigures figures) =>
        figures.Hours.GroupBy(h => (h.Weekday, h.Hour / 2 * 2)).ToDictionary(t => t.Key, t => (t.Sum(h => h.Bills), t.Sum(h => h.Total)));

    private static string NameOf((DayOfWeek Weekday, int Hour) time) => $"{time.Weekday} {time.Hour}";
}
