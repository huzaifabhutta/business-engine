using Engine.Contracts.Orders;
using Engine.Core.Refusals;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Orders;

/// <summary>Makes one order of two.</summary>
internal static class OrderUnion
{
    /// <summary>Says why two orders cannot become one, or null if they can.</summary>
    public static RefusedException? FindObstacle(Order staying, Order leaving) => (staying, leaving) switch
    {
        _ when (staying.Invoice ?? leaving.Invoice) is not null => new RefusedException("order.invoiced", "An invoice for one of these orders waits for its money."),
        _ when staying.CashHolderId != leaving.CashHolderId => new RefusedException("order.holders-differ", "Different people carry the money for these orders."),
        _ when staying.Content.Lines.Select(l => l.LineId).Intersect(leaving.Content.Lines.Select(l => l.LineId)).Any() =>
            new RefusedException("sale.line-repeated", "Two lines have the same ID."),
        _ => null,
    };

    /// <summary>Joins them.</summary>
    /// <returns>The order that has all lines now.</returns>
    public static async Task<Order> JoinAsync(Order staying, Order leaving, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (FindObstacle(staying, leaving) is { } obstacle) throw obstacle;

        // The advances were counted when they were received, so only their place changes.
        var joined = staying with
        {
            Content = staying.Content with
            {
                Lines = [.. staying.Content.Lines, .. leaving.Content.Lines],
                Advances = [.. staying.Content.Advances, .. leaving.Content.Advances],
            },
            Status = staying.Status < leaving.Status ? staying.Status : leaving.Status,
            Senders = [.. staying.Senders.Concat(leaving.Senders).DistinctBy(s => s.Sender)],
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
            moment.Context, "order.joined", joined, new { from = leaving.Content.OrderId, lines = leaving.Content.Lines }, transaction, cancel).ConfigureAwait(false);
        return joined;
    }
}
