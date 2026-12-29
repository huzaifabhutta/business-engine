using Engine.Contracts.Orders;
using Engine.Runtime.Commands;
using Engine.Runtime.Orders;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Requests;

/// <summary>Carries out <see cref="ReceiveRequests"/>.</summary>
public sealed class ReceiveRequestsHandler : ProgramCommandHandler<ReceiveRequests, int>
{
    /// <inheritdoc/>
    protected override async Task<int> HandleAsync(ReceiveRequests command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var known = (await transaction.Waiting.ReadAsync(cancel).ConfigureAwait(false)).ToDictionary(w => w.Listed.Content.OrderId);
        var (added, placed) = (0, 0);
        foreach (var listed in command.Requests)
        {
            var id = listed.Content.OrderId;
            var waiting = known.GetValueOrDefault(id);
            if (!listed.IsAccepted)
            {
                known.Remove(id);
                if (waiting is not null) continue;
                await transaction.Waiting.AddAsync(listed, cancel).ConfigureAwait(false);
                await transaction.Events.AddAsync("request.received", moment, listed, cancel).ConfigureAwait(false);
                added++;
            }
            else if (await transaction.Orders.FindAsync(id, cancel).ConfigureAwait(false) is null)
            {
                await PlaceAsync(listed, waiting?.UserId, moment, transaction, cancel).ConfigureAwait(false);
                placed++;
            }
        }

        // They became orders now, or the cloud ended them: refused, withdrawn, or too late.
        foreach (var id in known.Keys)
        {
            await transaction.Waiting.RemoveAsync(id, cancel).ConfigureAwait(false);
            await transaction.Events.AddAsync("request.ended", moment, new { orderId = id }, cancel).ConfigureAwait(false);
        }

        await transaction.Audit.AddAsync(moment.Context, "requests.received", null, new { added, placed, ended = known.Count }, cancel).ConfigureAwait(false);
        return placed;
    }

    /// <summary>
    /// The staff checked it when they accepted, and the customer was told. So nothing can refuse it any more, even if the menu has changed since.
    /// </summary>
    private static async Task PlaceAsync(ListedRequest listed, Guid? userId, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var person = moment.Settings.Staff.FirstOrDefault(s => s.UserId == userId);
        var by = person is null ? moment : moment with { Context = moment.Context with { UserId = person.UserId }, Operator = person };
        var order = new Order(listed.Content, FulfilmentStatus.Accepted, null, null, 1, moment.Time);
        await OrderRecorder.SaveAsync(order, "order.placed", by, transaction, cancel).ConfigureAwait(false);
        await OrderRecorder.AuditAsync(
            by.Context, "order.placed", order, new { listed.Content.Channel, lines = listed.Content.Lines.Count, listed.RequestedAt }, transaction, cancel).ConfigureAwait(false);
    }
}
