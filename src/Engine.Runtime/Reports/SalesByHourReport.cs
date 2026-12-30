using Engine.Contracts.Reports;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;

namespace Engine.Runtime.Reports;

/// <summary>Bills and money by weekday and hour. The weekday is that of the business day, so a late evening stays together.</summary>
public sealed class SalesByHourReport : IReport
{
    private static readonly ReportColumn[] Columns =
        [new("Weekday", ColumnKind.Text), new("Hour", ColumnKind.Text), new("Bills", ColumnKind.Quantity), new("Total", ColumnKind.Money)];

    /// <inheritdoc/>
    public string Name => "SalesByHour";

    /// <inheritdoc/>
    public string RequiredPermission => EnginePermissions.ViewReports;

    /// <inheritdoc/>
    public async Task<ReportTable> RunAsync(ReportRequest request, IReportReader reader, CancellationToken cancel)
    {
        var hours = new Dictionary<(DayOfWeek Weekday, int Hour), (int Position, int Bills, decimal Total)>();
        await foreach (var record in reader.ReadSalesAsync(request, cancel).ConfigureAwait(false))
        {
            var key = (record.BusinessDate.DayOfWeek, record.CompletedAt.Hour);
            var before = hours.GetValueOrDefault(key, (int.MaxValue, 0, 0));
            hours[key] = (Math.Min(before.Position, PositionOf(record)), before.Bills + (record.Kind == DocumentKind.Sale ? 1 : 0), before.Total + record.Total);
        }

        return new ReportTable(Columns,
        [
            // The week begins on Monday, and the night belongs to the evening before.
            .. hours.OrderBy(h => ((int)h.Key.Weekday + 6) % 7).ThenBy(h => h.Value.Position)
                .Select(h => new object?[] { h.Key.Weekday.ToString(), $"{h.Key.Hour:00}:00", (decimal)h.Value.Bills, h.Value.Total }),
        ]);
    }

    /// <summary>The hours since the business day began on the calendar, so one in the morning is 25.</summary>
    private static int PositionOf(SaleRecord record) =>
        ((DateOnly.FromDateTime(record.CompletedAt.DateTime).DayNumber - record.BusinessDate.DayNumber) * 24) + record.CompletedAt.Hour;
}
