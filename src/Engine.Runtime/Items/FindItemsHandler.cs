using Engine.Contracts.Items;
using Engine.Contracts.Security;
using Engine.Core.Billing;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Items;

/// <summary>Answers <see cref="FindItems"/>.</summary>
public sealed class FindItemsHandler : QueryHandler<FindItems, IReadOnlyList<ItemInfo>>
{
    private const int Most = 200;

    /// <inheritdoc/>
    public override string Permission => EnginePermissions.TakeOrders;

    /// <inheritdoc/>
    protected override async Task<IReadOnlyList<ItemInfo>> HandleAsync(
        FindItems query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var found = await transaction.Items.SearchAsync(query.Text, Most, cancel).ConfigureAwait(false);
        var exact = await transaction.Items.FindByCodeAsync(query.Text.Trim(), cancel).ConfigureAwait(false);
        var items = exact is { IsActive: true } ? found.Where(i => i.ItemId != exact.ItemId).Prepend(exact).Take(Most) : found;
        return [.. items.Select(ToInfo)];
    }

    internal static ItemInfo ToInfo(Item item) => new(
        item.ItemId, item.Code, item.Name, item.Unit, item.TaxCategory, item.Price.Amount, item.PriceBasis == PriceBasis.IncludesTax, item.IsStockTracked, item.Attributes);
}
