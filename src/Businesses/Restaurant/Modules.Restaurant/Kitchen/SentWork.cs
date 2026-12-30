using Engine.Contracts.Modules;
using Engine.Contracts.Orders;

namespace Modules.Restaurant.Kitchen;

/// <summary>A dish counts as started from the moment a place was told to make it.</summary>
internal sealed class SentWork : IStartedWork
{
    public async ValueTask<IReadOnlyDictionary<Guid, decimal>> FindAsync(Guid orderId, ModuleContext context, CancellationToken cancel) =>
        (await SentStore.ReadAsync(orderId, context.Tables, cancel).ConfigureAwait(false)).ToDictionary(s => s.LineId, s => s.Quantity);
}
