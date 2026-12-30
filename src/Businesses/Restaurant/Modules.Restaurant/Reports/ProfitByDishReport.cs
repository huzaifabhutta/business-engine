using Engine.Contracts.Reports;
using Modules.Restaurant.Costs;

namespace Modules.Restaurant.Reports;

/// <summary>
/// What each dish and size earned, the best first. A dish without a cost only shows how many were sold, so that all amounts in the last
/// row belong together.
/// </summary>
internal sealed class ProfitByDishReport : IReport
{
    public const string ReportName = "restaurant.profit-by-dish";

    public string Name => ReportName;

    public string RequiredPermission => RestaurantModule.ManageCosts;

    public async Task<ReportTable> RunAsync(ReportRequest request, IReportReader reader, CancellationToken cancel)
    {
        var costs = await CostStore.ReadAsync(reader.OwnTables, cancel).ConfigureAwait(false);
        var dishes = (await SoldDish.CountAsync(request, reader, cancel).ConfigureAwait(false)).Select(d => (
            Dish: d.Value,
            Earned: DishProfit.Calculate(d.Value.Quantity, d.Value.Net, d.Key.Size is { } size && costs.TryGetValue(size, out var cost) ? cost : null)));
        return new ReportTable(
            [
                new("Item", ColumnKind.Text), new("Quantity", ColumnKind.Quantity), new("Net", ColumnKind.Money), new("Cost", ColumnKind.Money),
                new("CostPercent", ColumnKind.Percent), new("Profit", ColumnKind.Money),
            ],
            [
                .. dishes.OrderBy(d => d.Earned is null).ThenByDescending(d => d.Earned?.Profit).ThenBy(d => d.Dish.Name, StringComparer.Ordinal)
                    .Select(d => new object?[] { d.Dish.Name, d.Dish.Quantity, d.Earned?.Net, d.Earned?.Cost, d.Earned?.CostPercent, d.Earned?.Profit }),
            ]);
    }
}
