using Engine.Runtime.Orders;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Requests;

/// <summary>Reads for a customer who has no account, and is only known by a secret of their phone or computer.</summary>
/// <param name="database">The database of the cloud.</param>
/// <param name="time">The clock.</param>
public sealed class SenderReader(IEngineDatabase database, TimeProvider time)
{
    /// <summary>The next day, nobody needs to see it any more. Whoever has the phone then may be somebody else.</summary>
    public static readonly TimeSpan Longest = TimeSpan.FromHours(12);

    /// <summary>Reads what a sender may see. An order that others placed is only shown when a request of this sender is a part of it.</summary>
    /// <param name="businessId">The business.</param>
    /// <param name="siteId">The site.</param>
    /// <param name="sender">What the phone or computer is known by.</param>
    /// <param name="place">Where it is.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>Everything, the newest first.</returns>
    public async Task<SenderView> ReadAsync(Guid businessId, Guid siteId, string sender, string place, CancellationToken cancel)
    {
        var now = time.GetUtcNow();
        var transaction = await database.BeginReadAsync(businessId, siteId, cancel).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
        {
            var (requests, orders) = (new List<SentRequest>(), new Dictionary<Guid, SharedOrder>());
            foreach (var request in await transaction.Requests.ReadOfSenderAsync(sender, now - Longest, cancel).ConfigureAwait(false))
            {
                if (await FindOrderAsync(request.Content.OrderId, transaction, cancel).ConfigureAwait(false) is { } order)
                    orders.TryAdd(order.Content.OrderId, new SharedOrder(order.Content.OrderId, order.Status, order.SaleId is not null, order.Content.Lines));
                else
                    requests.Add(new SentRequest(request.Content.OrderId, request.StateAt(now), request.AnswerBy, request.Reason, request.Content.Lines));
            }

            return new SenderView(
                await transaction.Requests.TakesOrdersAsync(now, cancel).ConfigureAwait(false), requests, [.. orders.Values],
                [.. (await transaction.Calls.ReadAsync(now, cancel).ConfigureAwait(false)).Where(c => c.Call.Place == place)]);
        }
    }

    /// <summary>Finds the order that has the lines now, after staff or a rule joined it with others.</summary>
    private static async Task<Order?> FindOrderAsync(Guid orderId, IEngineTransaction transaction, CancellationToken cancel)
    {
        var order = await transaction.Orders.FindAsync(orderId, cancel).ConfigureAwait(false);
        while (order?.JoinedInto is { } next) order = await transaction.Orders.FindAsync(next, cancel).ConfigureAwait(false);
        return order;
    }
}
