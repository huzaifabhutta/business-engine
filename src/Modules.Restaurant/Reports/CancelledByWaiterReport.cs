using Engine.Contracts.Reports;
using Engine.Contracts.Security;
using Modules.Restaurant.Kitchen;

namespace Modules.Restaurant.Reports;

/// <summary>In how many orders of each waiter something was cancelled after a kitchen had it.</summary>
internal sealed class CancelledByWaiterReport : IReport
{
    public const string ReportName = "restaurant.cancelled-by-waiter";

    public string Name => ReportName;

    public string RequiredPermission => EnginePermissions.ViewReports;

    public async Task<ReportTable> RunAsync(ReportRequest request, IReportReader reader, CancellationToken cancel) => new(
        [new("Waiter", ColumnKind.Person), new("SentOrders", ColumnKind.Quantity), new("CancelledOrders", ColumnKind.Quantity)],
        [
            .. (await TicketStore.CountByWaiterAsync(request, reader.OwnTables, cancel).ConfigureAwait(false))
                .Select(o => (object?[])[o.WaiterId, (decimal)o.Sent, (decimal)o.Cancelled]),
        ]);
}
