using Engine.Contracts.Reports;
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
        var dishes = await SoldDish.CountAsync(request, reader, cancel).ConfigureAwait(false);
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
}
