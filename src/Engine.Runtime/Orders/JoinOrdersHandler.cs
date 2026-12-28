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
    public override string Permission => EnginePermissions.Sell;

    /// <inheritdoc/>
    protected override async Task<int> HandleAsync(
        JoinOrders command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (command.IntoOrderId == command.FromOrderId) throw new RefusedException("order.same", "An order cannot be joined with itself.");
        var staying = await OrderRecorder.FindOpenAsync(command.IntoOrderId, command.IntoVersion, transaction, cancel).ConfigureAwait(false);
        var leaving = await OrderRecorder.FindOpenAsync(command.FromOrderId, command.FromVersion, transaction, cancel).ConfigureAwait(false);
        if (staying.CashHolderId != leaving.CashHolderId)
            throw new RefusedException("order.holders-differ", "Different people carry the money for these orders.");
        if (staying.Content.Lines.Select(l => l.LineId).Intersect(leaving.Content.Lines.Select(l => l.LineId)).Any())
            throw new RefusedException("sale.line-repeated", "Two lines have the same ID.");

        // The advances were counted when they were received, so only their place changes.
        var joined = staying with
        {
            Content = staying.Content with
            {
                Lines = [.. staying.Content.Lines, .. leaving.Content.Lines],
                Advances = [.. staying.Content.Advances, .. leaving.Content.Advances],
            },
            Status = staying.Status < leaving.Status ? staying.Status : leaving.Status,
            Version = staying.Version + 1,
        };
        var ended = leaving with
        {
            Content = leaving.Content with { Advances = [] },
            Status = FulfilmentStatus.Cancelled,
            JoinedInto = staying.Content.OrderId,
            Version = leaving.Version + 1,
        };

        // The ended order comes first, so that nobody ever sees its lines in two open orders.
        await OrderRecorder.SaveAsync(ended, "order.joined", moment, transaction, cancel).ConfigureAwait(false);
        await OrderRecorder.SaveAsync(joined, "order.changed", moment, transaction, cancel).ConfigureAwait(false);
        await OrderRecorder.AuditAsync(
            moment.Context, "order.joined", joined, new { from = command.FromOrderId, lines = leaving.Content.Lines }, transaction, cancel).ConfigureAwait(false);
        return joined.Version;
    }
}
