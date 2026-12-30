using Engine.Contracts.Orders;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Modules;

/// <summary>Lets a module see the open orders only during its turn.</summary>
/// <param name="orders">The orders.</param>
/// <param name="turn">The turn.</param>
internal sealed class TemporaryOrders(IOrderStore orders, ModuleTurn turn) : IOpenOrders
{
    public async Task<IReadOnlyList<OrderInfo>> ReadAsync(CancellationToken cancel) =>
        [.. (await turn.UseAsync(() => orders.ReadOpenAsync(cancel), cancel).ConfigureAwait(false)).Select(o => o.Describe())];
}
