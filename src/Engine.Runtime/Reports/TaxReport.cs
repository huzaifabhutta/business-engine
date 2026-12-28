using Engine.Contracts.Reports;
using Engine.Contracts.Security;

namespace Engine.Runtime.Reports;

/// <summary>Amount before tax and tax for each rate.</summary>
public sealed class TaxReport : IReport
{
    private static readonly ReportColumn[] Columns =
    [
        new("TaxRate", ColumnKind.Percent), new("Net", ColumnKind.Money), new("Tax", ColumnKind.Money), new("Total", ColumnKind.Money),
    ];

    /// <inheritdoc/>
    public string Name => "Tax";

    /// <inheritdoc/>
    public string RequiredPermission => EnginePermissions.ViewReports;

    /// <inheritdoc/>
    public async Task<ReportTable> RunAsync(ReportRequest request, IReportReader reader, CancellationToken cancel)
    {
        var rates = new SortedDictionary<decimal, (decimal Net, decimal Tax)>();
        await foreach (var record in reader.ReadSalesAsync(request, cancel).ConfigureAwait(false))
        {
            foreach (var line in record.Lines)
            {
                var rate = rates.GetValueOrDefault(line.TaxRatePercent);
                rates[line.TaxRatePercent] = (rate.Net + line.Net, rate.Tax + line.Tax);
            }
        }

        return new ReportTable(Columns, [.. rates.Select(r => new object?[] { r.Key, r.Value.Net, r.Value.Tax, r.Value.Net + r.Value.Tax })]);
    }
}
