using Engine.Contracts.Orders;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Orders;

/// <summary>Carries out <see cref="SplitOrder"/>.</summary>
public sealed class SplitOrderHandler : CommandHandler<SplitOrder, int>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.TakeOrders;

    /// <inheritdoc/>
    protected override async Task<int> HandleAsync(
        SplitOrder command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var before = await OrderRecorder.FindOpenAsync(command.OrderId, command.BasedOn, transaction, cancel).ConfigureAwait(false);
        if (await transaction.Orders.FindAsync(command.NewOrderId, cancel).ConfigureAwait(false) is not null)
            throw new RefusedException("order.exists", "This order was already placed.");
        if (before.Content.Advances.Count > 0)
            throw new RefusedException("order.split-advance", "An order with an advance payment cannot be split.");

        var lines = before.Content.Lines;
        var items = await SoldItems.FindAsync(lines, transaction, cancel).ConfigureAwait(false);
        var split = OrderSplit.Create(lines, command.Lines, items, moment);
        await SoldItems.FindAsync([.. split.Staying, .. split.Leaving], transaction, cancel).ConfigureAwait(false);

        var staying = before with { Content = before.Content with { Lines = split.Staying }, Version = before.Version + 1 };
        var created = before with { Content = before.Content with { OrderId = command.NewOrderId, Lines = split.Leaving }, Version = 1 };
        await transaction.Orders.SaveAsync(created, cancel).ConfigureAwait(false);

        // Says which part came from which line, so that modules can move what they know about it. It comes before the change of the
        // first order, which would otherwise look as if something was taken off.
        await transaction.Events.AddAsync(
            "order.split", moment, new { from = command.OrderId, lines = command.Lines, order = created }, cancel).ConfigureAwait(false);
        await OrderRecorder.SaveAsync(staying, "order.changed", moment, transaction, cancel).ConfigureAwait(false);
        await OrderRecorder.AuditAsync(
            moment.Context, "order.split", staying, new { into = command.NewOrderId, lines = command.Lines }, transaction, cancel).ConfigureAwait(false);
        return staying.Version;
    }
}
