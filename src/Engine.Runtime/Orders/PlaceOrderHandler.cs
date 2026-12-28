using Engine.Contracts.Orders;
using Engine.Contracts.Security;
using Engine.Core.Closing;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Orders;

/// <summary>Carries out <see cref="PlaceOrder"/>.</summary>
public sealed class PlaceOrderHandler : CommandHandler<PlaceOrder, Guid>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.Sell;

    /// <inheritdoc/>
    protected override async Task<Guid> HandleAsync(
        PlaceOrder command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var content = command.Order;
        if (await transaction.Orders.FindAsync(content.OrderId, cancel).ConfigureAwait(false) is not null)
            throw new RefusedException("order.exists", "This order was already placed.");
        moment.Modules.CheckAttributes(content.Attributes);
        await OrderRecorder.CheckAsync(content, transaction, cancel).ConfigureAwait(false);

        // Staff placed it at the site, so nobody has to accept it any more.
        var order = new Order(content, FulfilmentStatus.Accepted, null, null, 1, moment.Time);
        await OrderRecorder.SaveAsync(order, "order.placed", moment, transaction, cancel).ConfigureAwait(false);
        await OrderRecorder.PostAdvancesAsync(content.OrderId, content.Advances, CashMovementKind.PaidIn, moment, transaction, cancel).ConfigureAwait(false);
        await OrderRecorder.AuditAsync(moment.Context, "order.placed", order, new { content.Channel, lines = content.Lines.Count }, transaction, cancel)
            .ConfigureAwait(false);
        return content.OrderId;
    }
}
