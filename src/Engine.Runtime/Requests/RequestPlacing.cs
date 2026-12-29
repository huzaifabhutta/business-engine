using Engine.Contracts.Commands;
using Engine.Contracts.Orders;
using Engine.Core.Refusals;
using Engine.Runtime.Orders;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Requests;

/// <summary>Finds out where a request belongs, whether it still needs the staff, and makes the order of it.</summary>
internal static class RequestPlacing
{
    /// <summary>
    /// Accepts a request for the person who accepted this sender before, if a module says that it adds to that order and the site can make it.
    /// Otherwise the staff see it like any other.
    /// </summary>
    /// <returns>The answer with that person, or null if the staff have to answer.</returns>
    public static async Task<(RequestAnswer Answer, Guid UserId)?> TryAcceptAsync(ListedRequest listed, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (listed.Sender is null) return null;
        var (order, decision) = await FindOrderAsync(listed, moment, transaction, cancel).ConfigureAwait(false);

        // Whatever a module says, the staff see the first request of everybody.
        if (decision is not { GoesAhead: true } || order?.Senders.FirstOrDefault(s => s.Sender == listed.Sender) is not { } known) return null;
        if (FindPerson(known.AcceptedBy, moment) is not { } by) return null;
        try
        {
            await OrderRecorder.CheckAsync(listed.Content, null, by, transaction, cancel).ConfigureAwait(false);
        }
        catch (Exception refusal) when (refusal is RefusedException or CommandRefusedException)
        {
            return null;
        }

        return (new RequestAnswer(listed.Content.OrderId, IsAccepted: true, null), known.AcceptedBy);
    }

    /// <summary>
    /// The staff checked it when they accepted, and the customer was told. So nothing can refuse it any more, even if what is offered has changed since.
    /// </summary>
    public static async Task PlaceAsync(ListedRequest listed, Guid? userId, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var person = FindPerson(userId, moment);
        var by = person ?? moment;

        // Before it is saved, because then it is an open order itself.
        var (into, _) = await FindOrderAsync(listed, by, transaction, cancel).ConfigureAwait(false);
        var order = new Order(listed.Content, FulfilmentStatus.Accepted, null, null, 1, moment.Time)
        {
            Senders = person is not null && listed.Sender is { } sender ? [new OrderSender(sender, person.Operator.UserId)] : [],
        };
        await OrderRecorder.SaveAsync(order, "order.placed", by, transaction, cancel).ConfigureAwait(false);
        await OrderRecorder.AuditAsync(
            by.Context, "order.placed", order, new { listed.Content.Channel, lines = listed.Content.Lines.Count, listed.RequestedAt }, transaction, cancel).ConfigureAwait(false);

        // First it was an order of its own, so that whoever makes it hears of exactly these lines.
        if (into is not null && OrderUnion.FindObstacle(into, order) is null) await OrderUnion.JoinAsync(into, order, by, transaction, cancel).ConfigureAwait(false);
    }

    private static async Task<(Order? Order, RequestDecision? Decision)> FindOrderAsync(
        ListedRequest listed, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var open = await transaction.Orders.ReadOpenAsync(cancel).ConfigureAwait(false);
        OpenOrder[] seen = [.. open.Select(o => new OpenOrder(o.Content, listed.Sender is not null && o.Senders.Any(s => s.Sender == listed.Sender)))];
        try
        {
            var decision = await moment.Modules.DecideRequestAsync(listed.Content, seen, moment, transaction, cancel).ConfigureAwait(false);
            return (open.FirstOrDefault(o => o.Content.OrderId == decision?.OrderId), decision);
        }
        catch (Exception problem) when (problem is RefusedException or CommandRefusedException)
        {
            // A module that fails here must not cost the order. It then waits for the staff, or stays an order of its own.
            return (null, null);
        }
    }

    private static SiteMoment? FindPerson(Guid? userId, SiteMoment moment) => moment.Settings.Staff.FirstOrDefault(s => s.UserId == userId) is { } person
        ? moment with { Context = moment.Context with { UserId = person.UserId }, Operator = person }
        : null;
}
