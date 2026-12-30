using Engine.Contracts.Reports;
using Engine.Contracts.Security;
using Modules.Restaurant.Kitchen;

namespace Modules.Restaurant.Reports;

/// <summary>
/// How long each place needs, from sending an order until someone marks it as done. The middle one of all orders counts and not the
/// average, because one order that was forgotten on the screen would spoil that.
/// </summary>
internal sealed class KitchenTimesReport : IReport
{
    public const string ReportName = "restaurant.kitchen-times";

    public string Name => ReportName;

    public string RequiredPermission => EnginePermissions.ViewReports;

    public async Task<ReportTable> RunAsync(ReportRequest request, IReportReader reader, CancellationToken cancel) => new(
        [
            new("Place", ColumnKind.Text), new("Finished", ColumnKind.Quantity), new("Usually", ColumnKind.Minutes),
            new("NineOfTen", ColumnKind.Minutes), new("NotMarked", ColumnKind.Quantity),
        ],
        [
            .. (await TicketStore.ReadMinutesAsync(request, reader.OwnTables, cancel).ConfigureAwait(false)).Select(place =>
            {
                var times = new KitchenTimes(place);
                return (object?[])[place.Key.Name, (decimal)times.Finished, times.Usually, times.NineOfTen, (decimal)times.NotMarked];
            }),
        ]);
}
