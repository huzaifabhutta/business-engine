using Engine.Contracts.Commands;
using Engine.Contracts.Orders;
using Engine.Core.Closing;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Orders;

/// <summary>Carries out <see cref="ChangeOrder"/>.</summary>
/// <param name="time">The clock.</param>
public sealed class ChangeOrderHandler(TimeProvider time) : CommandHandler<ChangeOrder, int>
{
    /// <inheritdoc/>
    protected override async Task<int> HandleAsync(
        ChangeOrder command, CommandContext context, IEngineTransaction transaction, CancellationToken cancel)
    {
        var content = command.Order;
        var moment = await SiteMoment.ReadAsync(time, context, transaction, cancel).ConfigureAwait(false);
        var before = await OrderRecorder.FindAsync(content.OrderId, transaction, cancel).ConfigureAwait(false);
        if (!before.IsOpen) throw new RefusedException("order.finished", "This order can no longer be changed.");
        if (before.Version != command.BasedOn)
            throw new RefusedException("order.changed-meanwhile", "Someone else changed this order. Please look at it again.");
        await OrderRecorder.CheckAsync(content, transaction, cancel).ConfigureAwait(false);

        var paid = before.Content.Advances;
        if (!content.Advances.Take(paid.Count).SequenceEqual(paid))
            throw new RefusedException("order.advance-changed", "An advance payment that was received cannot be changed.");

        var order = before with { Content = content, Version = before.Version + 1 };
        await OrderRecorder.SaveAsync(order, "order.changed", moment, transaction, cancel).ConfigureAwait(false);
        await OrderRecorder.PostAdvancesAsync(
            content.OrderId, content.Advances.Skip(paid.Count), CashMovementKind.PaidIn, moment, transaction, cancel).ConfigureAwait(false);
        await OrderRecorder.AuditAsync(
            context, "order.changed", order, new { before = before.Content.Lines, after = content.Lines }, transaction, cancel).ConfigureAwait(false);
        return order.Version;
    }
}
