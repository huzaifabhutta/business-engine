using Engine.Contracts.Reports;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Modules.Restaurant.Menu;

namespace Modules.Restaurant.Reports;

/// <summary>What was sold of each dish and size, with the part of the menu that it belongs to now. The best sellers come first.</summary>
internal sealed class SalesByDishReport : IReport
{
    public const string ReportName = "restaurant.sales-by-dish";

    public string Name => ReportName;

    public string RequiredPermission => EnginePermissions.ViewReports;

    public async Task<ReportTable> RunAsync(ReportRequest request, IReportReader reader, CancellationToken cancel)
    {
        var groups = (await MenuStore.ReadGroupsAsync(reader.OwnTables, cancel).ConfigureAwait(false)).ToDictionary(g => g.GroupId, g => g.Name);
        var parts = (await MenuStore.ReadDishesAsync(reader.OwnTables, cancel).ConfigureAwait(false)).ToDictionary(d => d.ItemId, d => d.GroupId);
        var dishes = new Dictionary<(Guid Item, Guid? Size), Sold>();
        await foreach (var record in reader.ReadSalesAsync(request, cancel).ConfigureAwait(false))
        {
            var counted = new HashSet<(Guid, Guid?)>();
            foreach (var line in record.Lines)
            {
                var sold = dishes.GetValueOrDefault((line.ItemId, line.VariantId), new Sold(line.Name, 0, 0, 0, 0));

                // The name on a bill also lists the extras, so the shortest one is that of the dish.
                dishes[(line.ItemId, line.VariantId)] = new Sold(
                    line.Name.Length < sold.Name.Length ? line.Name : sold.Name,
                    sold.Bills + (record.Kind == DocumentKind.Sale && counted.Add((line.ItemId, line.VariantId)) ? 1 : 0), sold.Quantity + line.Quantity, sold.Net + line.Net, sold.Tax + line.Tax);
            }
        }

        return new ReportTable(
            [
                new("MenuGroup", ColumnKind.Text), new("Item", ColumnKind.Text), new("OnBills", ColumnKind.Quantity), new("Quantity", ColumnKind.Quantity),
                new("Net", ColumnKind.Money), new("Tax", ColumnKind.Money), new("Total", ColumnKind.Money),
            ],
            [
                .. dishes.OrderByDescending(d => d.Value.Net + d.Value.Tax).ThenBy(d => d.Value.Name, StringComparer.Ordinal).Select(d => new object?[]
                {
                    parts.TryGetValue(d.Key.Item, out var group) ? groups.GetValueOrDefault(group) : null,
                    d.Value.Name, (decimal)d.Value.Bills, d.Value.Quantity, d.Value.Net, d.Value.Tax, d.Value.Net + d.Value.Tax,
                }),
            ]);
    }

    private sealed record Sold(string Name, int Bills, decimal Quantity, decimal Net, decimal Tax);
}
