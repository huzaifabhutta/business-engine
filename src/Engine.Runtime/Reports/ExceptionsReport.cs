using Engine.Contracts.Reports;
using Engine.Contracts.Security;

namespace Engine.Runtime.Reports;

/// <summary>Discounts, lower prices, returns, cancellations and duplicate receipts, by operator and by who allowed it.</summary>
public sealed class ExceptionsReport : IReport
{
    private static readonly ReportColumn[] Columns =
    [
        new("Operator", ColumnKind.Text), new("Exception", ColumnKind.Text), new("Count", ColumnKind.Quantity), new("Amount", ColumnKind.Money),
        new("Approver", ColumnKind.Text),
    ];

    /// <inheritdoc/>
    public string Name => "Exceptions";

    /// <inheritdoc/>
    public string RequiredPermission => EnginePermissions.ViewReports;

    /// <inheritdoc/>
    public async Task<ReportTable> RunAsync(ReportRequest request, IReportReader reader, CancellationToken cancel)
    {
        var records = await reader.ReadExceptionsAsync(request, cancel).ConfigureAwait(false);
        return new ReportTable(Columns,
        [
            .. records.GroupBy(r => (r.OperatorId, r.Kind, r.ApproverId)).Select(g => (g.Last().OperatorName, g.Key.OperatorId, g.Key.Kind, Count: g.Count(), Sum: g.Sum(r => r.Amount), g.Last().ApproverName))
                .OrderBy(g => g.OperatorName, StringComparer.Ordinal).ThenBy(g => g.OperatorId).ThenBy(g => g.Kind).ThenBy(g => g.ApproverName, StringComparer.Ordinal)
                .Select(g => new object?[] { g.OperatorName, g.Kind.ToString(), (decimal)g.Count, g.Sum, g.ApproverName }),
        ]);
    }
}
