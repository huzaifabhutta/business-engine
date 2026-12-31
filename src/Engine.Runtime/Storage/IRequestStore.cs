using Engine.Runtime.Requests;

namespace Engine.Runtime.Storage;

/// <summary>Orders that customers asked a site for over the internet. Only the cloud uses it.</summary>
public interface IRequestStore
{
    /// <summary>Whether the site can hear of an order now.</summary>
    /// <param name="now">The time.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>False when it had no contact for a while, or never.</returns>
    Task<bool> IsOpenAsync(DateTimeOffset now, CancellationToken cancel);

    /// <summary>Whether the site can also take a new order now. Without a valid licence, it only finishes what is open.</summary>
    /// <param name="now">The time.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>False when it had no contact for a while, or when its licence has ended.</returns>
    Task<bool> TakesOrdersAsync(DateTimeOffset now, CancellationToken cancel);

    /// <summary>Reads what one phone or computer asked for.</summary>
    /// <param name="sender">What it is known by.</param>
    /// <param name="since">Nothing older.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The requests, the newest first.</returns>
    Task<IReadOnlyList<OrderRequest>> ReadOfSenderAsync(string sender, DateTimeOffset since, CancellationToken cancel);

    /// <summary>Reads what the site can still answer.</summary>
    /// <param name="now">The time.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The requests without an answer, the oldest first.</returns>
    Task<IReadOnlyList<OrderRequest>> ReadWaitingAsync(DateTimeOffset now, CancellationToken cancel);

    /// <summary>Adds a request.</summary>
    /// <param name="request">The request.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when it is saved.</returns>
    Task AddAsync(OrderRequest request, CancellationToken cancel);

    /// <summary>Finds a request.</summary>
    /// <param name="orderId">The order.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The request, or null.</returns>
    Task<OrderRequest?> FindAsync(Guid orderId, CancellationToken cancel);

    /// <summary>Ends a request, in one step and only once.</summary>
    /// <param name="orderId">The order.</param>
    /// <param name="state">How it ends.</param>
    /// <param name="reason">Why, if the site does not make it.</param>
    /// <param name="now">The time. After the last moment for an answer, nothing counts any more.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>True if this counts. False if something else was first, or if there is no such request.</returns>
    Task<bool> EndAsync(Guid orderId, RequestState state, string? reason, DateTimeOffset now, CancellationToken cancel);
}
