using Engine.Contracts.Orders;
using Engine.Contracts.Security;
using Engine.Core.Closing;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Orders;

/// <summary>Carries out <see cref="ChangeOrder"/>.</summary>
public sealed class ChangeOrderHandler : CommandHandler<ChangeOrder, int>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.TakeOrders;

    /// <inheritdoc/>
    protected override async Task<int> HandleAsync(
        ChangeOrder command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var content = command.Order;
        var before = await OrderRecorder.FindOpenAsync(content.OrderId, command.BasedOn, transaction, cancel).ConfigureAwait(false);
        await OrderRecorder.CheckAsync(content, before.Content, moment, transaction, cancel).ConfigureAwait(false);

        var paid = before.Content.Advances;
        if (!content.Advances.Take(paid.Count).SequenceEqual(paid))
            throw new RefusedException("order.advance-changed", "An advance payment that was received cannot be changed.");

        await StartedWork.CheckAsync(before.Content, content, command.Reason, moment, transaction, cancel).ConfigureAwait(false);

        var order = before with { Content = content, Version = before.Version + 1 };
        await OrderRecorder.SaveAsync(order, "order.changed", moment, transaction, cancel).ConfigureAwait(false);
        await OrderRecorder.PostAdvancesAsync(
            content.OrderId, content.Advances.Skip(paid.Count), CashMovementKind.PaidIn, moment, transaction, cancel).ConfigureAwait(false);

        // Whoever looks for what was taken off orders finds it without reading every change.
        var isLess = before.Content.Lines.Any(b => content.Lines.Where(l => l.LineId == b.LineId).Sum(l => l.Quantity) < b.Quantity);
        await OrderRecorder.AuditAsync(
            moment.Context, isLess ? "order.reduced" : "order.changed", order, new { before = before.Content.Lines, after = content.Lines, command.Reason }, transaction, cancel).ConfigureAwait(false);
        return order.Version;
    }
}
