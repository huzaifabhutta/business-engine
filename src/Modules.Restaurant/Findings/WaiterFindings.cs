using Engine.Contracts.Findings;
using Engine.Contracts.Reports;
using Engine.Contracts.Security;
using Modules.Restaurant.Kitchen;
using Modules.Restaurant.Reports;

namespace Modules.Restaurant.Findings;

/// <summary>Waiters whose orders are cancelled far more often than those of the others. A reason to ask and no proof, so only a notice.</summary>
internal sealed class WaiterFindings : IFindingSource
{
    public string RequiredPermission => EnginePermissions.ViewReports;

    public async Task<IReadOnlyList<Finding>> FindAsync(FindingBasis basis, IReportReader reader, CancellationToken cancel)
    {
        var all = await TicketStore.CountByWaiterAsync(basis.Period, reader.OwnTables, cancel).ConfigureAwait(false);
        var (sent, cancelled) = (all.Sum(w => w.Sent), all.Sum(w => w.Cancelled));
        var found = new List<Finding>();
        foreach (var waiter in all.Where(w => basis.People.ContainsKey(w.WaiterId)).OrderByDescending(w => w.Cancelled))
        {
            if (Yardstick.FindExpected(waiter.Cancelled, waiter.Sent, cancelled - waiter.Cancelled, sent - waiter.Sent) is { } expected)
            {
                found.Add(new Finding(
                    "restaurant.often-cancelled", FindingTone.Notice, basis.People[waiter.WaiterId], ColumnKind.Quantity, waiter.Cancelled, expected,
                    CancelledByWaiterReport.ReportName));
            }
        }

        return found;
    }
}
