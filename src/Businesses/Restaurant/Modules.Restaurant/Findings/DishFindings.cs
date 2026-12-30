using Engine.Contracts.Findings;
using Engine.Contracts.Reports;
using Engine.Contracts.Security;
using Modules.Restaurant.Menu;
using Modules.Restaurant.Reports;

namespace Modules.Restaurant.Findings;

/// <summary>Dishes that are on the menu, but on fewer than one of 200 bills. Only four weeks are long enough to say that.</summary>
internal sealed class DishFindings : IFindingSource
{
    private const int FewestDays = 28;
    private const int BillsPerOrder = 200;
    private const int MostNamed = 5;

    public string RequiredPermission => EnginePermissions.ViewReports;

    public async Task<IReadOnlyList<Finding>> FindAsync(FindingBasis basis, IReportReader reader, CancellationToken cancel)
    {
        var period = basis.Period;
        if (period.To.DayNumber - period.From.DayNumber + 1 < FewestDays || basis.Figures.Bills < BillsPerOrder) return [];
        var sold = basis.Figures.Items.GroupBy(i => i.ItemId).ToDictionary(i => i.Key, i => i.Sum(size => size.Bills));
        return
        [
            .. (await MenuStore.ReadDishesSinceAsync(period.From, reader.OwnTables, cancel).ConfigureAwait(false))
                .Where(basis.Items.ContainsKey).Select(d => (Name: basis.Items[d], Bills: sold.GetValueOrDefault(d)))
                .Where(d => d.Bills * BillsPerOrder < basis.Figures.Bills)
                .OrderBy(d => d.Bills).ThenBy(d => d.Name, StringComparer.Ordinal).Take(MostNamed)
                .Select(d => new Finding("restaurant.dish-hardly-sold", FindingTone.Bad, d.Name, ColumnKind.Quantity, d.Bills, null, SalesByDishReport.ReportName)),
        ];
    }
}
