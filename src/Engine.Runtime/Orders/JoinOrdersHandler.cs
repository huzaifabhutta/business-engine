using Engine.Contracts.Orders;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Orders;

/// <summary>Carries out <see cref="JoinOrders"/>.</summary>
public sealed class JoinOrdersHandler : CommandHandler<JoinOrders, int>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.TakeOrders;

    /// <inheritdoc/>
    protected override async Task<int> HandleAsync(
        JoinOrders command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (command.IntoOrderId == command.FromOrderId) throw new RefusedException("order.same", "An order cannot be joined with itself.");
        var staying = await OrderRecorder.FindOpenAsync(command.IntoOrderId, command.IntoVersion, transaction, cancel).ConfigureAwait(false);
        var leaving = await OrderRecorder.FindOpenAsync(command.FromOrderId, command.FromVersion, transaction, cancel).ConfigureAwait(false);
        return (await OrderUnion.JoinAsync(staying, leaving, moment, transaction, cancel).ConfigureAwait(false)).Version;
    }
}
