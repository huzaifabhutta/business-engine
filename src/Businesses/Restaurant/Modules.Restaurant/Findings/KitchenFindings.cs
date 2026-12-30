using Engine.Contracts.Findings;
using Engine.Contracts.Reports;
using Engine.Contracts.Security;
using Modules.Restaurant.Kitchen;
using Modules.Restaurant.Reports;

namespace Modules.Restaurant.Findings;

/// <summary>Kitchens that became slower or faster, and one that is much slower than all others.</summary>
internal sealed class KitchenFindings : IFindingSource
{
    private const int FewestOrders = 30;

    // Where many orders are never marked as done, the marked ones say little about the others.
    private const int FewestMarkedPercent = 70;

    public string RequiredPermission => EnginePermissions.ViewReports;

    public async Task<IReadOnlyList<Finding>> FindAsync(FindingBasis basis, IReportReader reader, CancellationToken cancel)
    {
        var now = await ReadAsync(basis.Period, reader, cancel).ConfigureAwait(false);
        var before = basis.EarlierPeriod is { } earlier ? await ReadAsync(earlier, reader, cancel).ConfigureAwait(false) : [];
        var found = new List<Finding>();
        foreach (var (place, minutes) in now)
        {
            if (!before.TryGetValue(place, out var usual) || !IsClear(usual, minutes)) continue;
            found.Add(minutes > usual
                ? ToFinding("restaurant.kitchen-slower", FindingTone.Bad, place.Name, minutes, usual)
                : ToFinding("restaurant.kitchen-faster", FindingTone.Good, place.Name, minutes, usual));
        }

        // Places cook different things, so this can be right as it is.
        var slowest = now.OrderByDescending(p => p.Value).Take(2).ToArray();
        if (slowest is [var first, var second] && first.Value * 2 >= second.Value * 3 && first.Value - second.Value >= 5)
            found.Add(ToFinding("restaurant.kitchen-slowest", FindingTone.Notice, first.Key.Name, first.Value, second.Value));
        return found;
    }

    /// <summary>At least a quarter, and at least three minutes. Nobody notices less.</summary>
    private static bool IsClear(decimal before, decimal now) => Math.Abs(now - before) >= 3 && Math.Abs(now - before) * 4 >= before;

    private static async Task<Dictionary<(Guid PlaceId, string Name), decimal>> ReadAsync(ReportRequest period, IReportReader reader, CancellationToken cancel) =>
        (await TicketStore.ReadMinutesAsync(period, reader.OwnTables, cancel).ConfigureAwait(false)).Select(p => (Place: p.Key, Times: new KitchenTimes(p)))
            .Where(p => p.Times.Finished >= FewestOrders && p.Times.Finished * 100 >= FewestMarkedPercent * (p.Times.Finished + p.Times.NotMarked))
            .ToDictionary(p => p.Place, p => p.Times.Usually!.Value);

    private static Finding ToFinding(string name, FindingTone tone, string place, decimal minutes, decimal compared) =>
        new(name, tone, place, ColumnKind.Minutes, minutes, compared, KitchenTimesReport.ReportName);
}
