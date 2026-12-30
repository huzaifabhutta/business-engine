using Engine.Contracts.Findings;
using Engine.Contracts.Reports;
using Modules.Restaurant.Costs;
using Modules.Restaurant.Reports;

namespace Modules.Restaurant.Findings;

/// <summary>The dish that earns most, those that are sold for less than they cost, and those whose cost takes half of the price or more.</summary>
internal sealed class ProfitFindings : IFindingSource
{
    private const int FewestBills = 10;
    private const int MostNamed = 3;
    private const int HighCostPercent = 50;

    public string RequiredPermission => RestaurantModule.ManageCosts;

    public async Task<IReadOnlyList<Finding>> FindAsync(FindingBasis basis, IReportReader reader, CancellationToken cancel)
    {
        var costs = await CostStore.ReadAsync(reader.OwnTables, cancel).ConfigureAwait(false);
        var dishes = basis.Figures.Items.Where(i => i.Bills >= FewestBills && i.Net > 0 && basis.Items.ContainsKey(i.ItemId))
            .Select(i => (i.Name, Earned: DishProfit.Calculate(i.Quantity, i.Net, i.VariantId is { } size && costs.TryGetValue(size, out var cost) ? cost : null)))
            .Where(d => d.Earned is not null).Select(d => (d.Name, Earned: d.Earned!))
            .OrderByDescending(d => d.Earned.Profit).ThenBy(d => d.Name, StringComparer.Ordinal).ToArray();

        // Among one there is no best.
        var best = dishes is [{ Earned.Profit: > 0 } first, _, ..] ? first : default;
        return
        [
            .. best.Name is null ? Array.Empty<Finding>() : [ToFinding("restaurant.earns-most", FindingTone.Good, best.Name, ColumnKind.Money, best.Earned.Profit)],
            .. dishes.Where(d => d.Earned.Profit < 0).OrderBy(d => d.Earned.Profit).Take(MostNamed)
                .Select(d => ToFinding("restaurant.below-cost", FindingTone.Bad, d.Name, ColumnKind.Money, d.Earned.Profit)),
            .. dishes.Where(d => d.Earned.Profit >= 0 && d.Earned.CostPercent >= HighCostPercent).OrderByDescending(d => d.Earned.CostPercent).Take(MostNamed)
                .Select(d => ToFinding("restaurant.earns-little", FindingTone.Bad, d.Name, ColumnKind.Percent, d.Earned.CostPercent!.Value)),
        ];
    }

    private static Finding ToFinding(string name, FindingTone tone, string dish, ColumnKind kind, decimal value) =>
        new(name, tone, dish, kind, value, null, ProfitByDishReport.ReportName);
}
