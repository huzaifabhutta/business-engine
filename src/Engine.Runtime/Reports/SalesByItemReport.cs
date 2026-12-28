using Engine.Contracts.Reports;
using Engine.Contracts.Security;

namespace Engine.Runtime.Reports;

/// <summary>Quantity and amounts for each item and variant, highest total first.</summary>
public sealed class SalesByItemReport : IReport
{
    private static readonly ReportColumn[] Columns =
    [
        new("Item", ColumnKind.Text), new("Quantity", ColumnKind.Quantity), new("Discount", ColumnKind.Money),
        new("Net", ColumnKind.Money), new("Tax", ColumnKind.Money), new("Total", ColumnKind.Money),
    ];

    /// <inheritdoc/>
    public string Name => "SalesByItem";

    /// <inheritdoc/>
    public string RequiredPermission => EnginePermissions.ViewReports;

    /// <inheritdoc/>
    public async Task<ReportTable> RunAsync(ReportRequest request, IReportReader reader, CancellationToken cancel)
    {
        var items = new Dictionary<(Guid Item, Guid? Variant), Totals>();
        await foreach (var record in reader.ReadSalesAsync(request, cancel).ConfigureAwait(false))
        {
            foreach (var line in record.Lines)
            {
                var item = items.GetValueOrDefault((line.ItemId, line.VariantId));
                items[(line.ItemId, line.VariantId)] = new Totals(
                    line.Name, item.Quantity + line.Quantity, item.Discount + line.Discount, item.Net + line.Net, item.Tax + line.Tax);
            }
        }

        return new ReportTable(Columns,
        [
            .. items.Values.OrderByDescending(i => i.Net + i.Tax).ThenBy(i => i.Name, StringComparer.Ordinal)
                .Select(i => new object?[] { i.Name, i.Quantity, i.Discount, i.Net, i.Tax, i.Net + i.Tax }),
        ]);
    }

    /// <param name="Name">The name on the latest sale, in case the item was renamed.</param>
    /// <param name="Quantity">Sold minus returned.</param>
    /// <param name="Discount">All discount.</param>
    /// <param name="Net">Before tax.</param>
    /// <param name="Tax">The tax.</param>
    private readonly record struct Totals(string Name, decimal Quantity, decimal Discount, decimal Net, decimal Tax);
}
