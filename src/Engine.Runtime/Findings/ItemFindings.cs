using Engine.Contracts.Findings;
using Engine.Contracts.Reports;
using Engine.Contracts.Security;

namespace Engine.Runtime.Findings;

/// <summary>Items that are bought clearly more or less often than before.</summary>
public sealed class ItemFindings : IFindingSource
{
    private const int MostOfEach = 3;

    /// <inheritdoc/>
    public string RequiredPermission => EnginePermissions.ViewReports;

    /// <inheritdoc/>
    public Task<IReadOnlyList<Finding>> FindAsync(FindingBasis basis, IReportReader reader, CancellationToken cancel)
    {
        if (basis.EarlierFigures is not { } earlier) return Task.FromResult<IReadOnlyList<Finding>>([]);

        // What is no longer for sale is no news. The owner took it off.
        var before = earlier.Items.ToDictionary(i => (i.ItemId, i.VariantId), i => i.Bills);
        var changes = basis.Figures.Items.Where(i => i.Bills > 0 && basis.Items.ContainsKey(i.ItemId))
            .Select(i => (Item: i, Before: before.GetValueOrDefault((i.ItemId, i.VariantId))))
            .Where(c => Yardstick.IsClearlyDifferent(c.Before, c.Item.Bills))
            .OrderByDescending(c => Math.Abs(c.Item.Bills - c.Before)).ThenBy(c => c.Item.Name, StringComparer.Ordinal).ToArray();
        return Task.FromResult<IReadOnlyList<Finding>>(
        [
            .. changes.Where(c => c.Item.Bills > c.Before).Take(MostOfEach).Select(c => ToFinding("ItemRose", FindingTone.Good, c)),
            .. changes.Where(c => c.Item.Bills < c.Before).Take(MostOfEach).Select(c => ToFinding("ItemFell", FindingTone.Bad, c)),
        ]);
    }

    private static Finding ToFinding(string name, FindingTone tone, (ItemFigures Item, int Before) change) =>
        new(name, tone, change.Item.Name, ColumnKind.Quantity, change.Item.Bills, change.Before, "SalesByItem");
}
