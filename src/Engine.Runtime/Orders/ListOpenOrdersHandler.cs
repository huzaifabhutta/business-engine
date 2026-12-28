using Engine.Contracts.Orders;
using Engine.Contracts.Security;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Orders;

/// <summary>Answers <see cref="ListOpenOrders"/>.</summary>
public sealed class ListOpenOrdersHandler : QueryHandler<ListOpenOrders, IReadOnlyList<OrderInfo>>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.Sell;

    /// <inheritdoc/>
    protected override async Task<IReadOnlyList<OrderInfo>> HandleAsync(
        ListOpenOrders query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel) =>
        [
            .. (await transaction.Orders.ReadOpenAsync(cancel).ConfigureAwait(false))
                .Select(o => new OrderInfo(o.Content, o.Status, o.CashHolderId, o.Version, o.PlacedAt)),
        ];
}
