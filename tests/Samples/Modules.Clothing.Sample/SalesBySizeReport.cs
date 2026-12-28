using Engine.Contracts.Reports;
using Engine.Contracts.Security;

namespace Modules.Clothing.Sample;

internal sealed class SalesBySizeReport : IReport
{
    public string Name => "clothing.sales-by-size";

    public string RequiredPermission => EnginePermissions.ViewReports;

    public async Task<ReportTable> RunAsync(ReportRequest request, IReportReader reader, CancellationToken cancel)
    {
        var sizes = (await VariantTable.ReadAllAsync(reader.OwnTables, cancel).ConfigureAwait(false)).ToDictionary(v => v.VariantId, v => v.Size);
        var totals = new SortedDictionary<string, (decimal Quantity, decimal Net)>(StringComparer.Ordinal);
        await foreach (var record in reader.ReadSalesAsync(request, cancel).ConfigureAwait(false))
        {
            foreach (var line in record.Lines)
            {
                if (line.VariantId is not { } variant || !sizes.TryGetValue(variant, out var size)) continue;
                var total = totals.GetValueOrDefault(size);
                totals[size] = (total.Quantity + line.Quantity, total.Net + line.Net);
            }
        }

        return new ReportTable(
            [new("Size", ColumnKind.Text), new("Quantity", ColumnKind.Quantity), new("Net", ColumnKind.Money)],
            [.. totals.Select(t => new object?[] { t.Key, t.Value.Quantity, t.Value.Net })]);
    }
}
