using Engine.Contracts.Reports;
using Engine.Contracts.Security;

namespace Engine.Runtime.Reports;

/// <summary>The stock before the period, what came and went, and what is there now.</summary>
public sealed class StockReport : IReport
{
    private static readonly ReportColumn[] Columns =
    [
        new("SiteId", ColumnKind.Text), new("Item", ColumnKind.Text), new("VariantId", ColumnKind.Text), new("StockTag", ColumnKind.Text),
        new("Location", ColumnKind.Text), new("Unit", ColumnKind.Text), new("Before", ColumnKind.Quantity), new("In", ColumnKind.Quantity),
        new("Out", ColumnKind.Quantity), new("OnHand", ColumnKind.Quantity),
    ];

    /// <inheritdoc/>
    public string Name => "Stock";

    /// <inheritdoc/>
    public string RequiredPermission => EnginePermissions.ViewReports;

    /// <inheritdoc/>
    public async Task<ReportTable> RunAsync(ReportRequest request, IReportReader reader, CancellationToken cancel) => new(
        Columns,
        [
            .. (await reader.ReadStockAsync(request, cancel).ConfigureAwait(false)).Select(s => new object?[]
            {
                s.SiteId.ToString(), s.ItemName, s.VariantId?.ToString(), s.StockTag, s.Location, s.Unit, s.Before, s.In, s.Out,
                s.Before + s.In - s.Out,
            }),
        ]);
}
