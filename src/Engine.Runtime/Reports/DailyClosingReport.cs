using Engine.Contracts.Reports;
using Engine.Contracts.Security;
using Engine.Core.Amounts;
using Engine.Core.Closing;

namespace Engine.Runtime.Reports;

/// <summary>The cash of each holder: what should be there, and what was counted.</summary>
public sealed class DailyClosingReport : IReport
{
    private static readonly ReportColumn[] Columns =
    [
        new("BusinessDate", ColumnKind.Date), new("SiteId", ColumnKind.Text), new("CashHolder", ColumnKind.Text),
        new("OpeningFloat", ColumnKind.Money), new("Sales", ColumnKind.Money), new("Refunds", ColumnKind.Money),
        new("PaidIn", ColumnKind.Money), new("PaidOut", ColumnKind.Money), new("Handovers", ColumnKind.Money), new("Expected", ColumnKind.Money),
        new("Counted", ColumnKind.Money), new("Difference", ColumnKind.Money),
    ];

    /// <inheritdoc/>
    public string Name => "DailyClosing";

    /// <inheritdoc/>
    public string RequiredPermission => EnginePermissions.ViewReports;

    /// <inheritdoc/>
    public async Task<ReportTable> RunAsync(ReportRequest request, IReportReader reader, CancellationToken cancel) =>
        new(Columns, [.. (await reader.ReadClosingsAsync(request, cancel).ConfigureAwait(false)).Select(ToRow)]);

    private static object?[] ToRow(ClosingRecord record)
    {
        CashMovement[] movements =
        [
            new(record.HolderId, CashMovementKind.OpeningFloat, new Money(record.OpeningFloat)),
            new(record.HolderId, CashMovementKind.Sale, new Money(record.Sales)),
            new(record.HolderId, CashMovementKind.Refund, new Money(record.Refunds)),
            new(record.HolderId, CashMovementKind.PaidIn, new Money(record.PaidIn)),
            new(record.HolderId, CashMovementKind.PaidOut, new Money(record.PaidOut)),
            new(record.HolderId, record.Handovers < 0 ? CashMovementKind.HandedOver : CashMovementKind.TakenOver, new Money(Math.Abs(record.Handovers))),
        ];

        // The same rule as at the closing itself.
        var closing = CashClosing.Close(record.HolderId, movements, new Money(record.Counted ?? 0));
        return
        [
            record.BusinessDate, record.SiteId.ToString(), record.HolderName, record.OpeningFloat, record.Sales, record.Refunds, record.PaidIn,
            record.PaidOut, record.Handovers, closing.Expected.Amount, record.Counted, record.Counted is null ? null : closing.Difference.Amount,
        ];
    }
}
