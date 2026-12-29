using Engine.Runtime.Requests;

namespace Engine.Runtime.Storage;

/// <summary>Orders that customers asked a site for over the internet. Only the cloud uses it.</summary>
public interface IRequestStore
{
    /// <summary>Notes that the site asked what waits for it, and so has contact.</summary>
    /// <param name="now">The time.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when it is saved.</returns>
    Task NoteContactAsync(DateTimeOffset now, CancellationToken cancel);

    /// <summary>Whether the site can hear of an order now.</summary>
    /// <param name="now">The time.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>False when it had no contact for a while, or never.</returns>
    Task<bool> IsOpenAsync(DateTimeOffset now, CancellationToken cancel);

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

    /// <summary>Reads what concerns the site: requests that it can answer, and accepted ones until the cloud has the order that the site made of it.</summary>
    /// <param name="now">The time.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The requests, the oldest first.</returns>
    Task<IReadOnlyList<OrderRequest>> ReadForSiteAsync(DateTimeOffset now, CancellationToken cancel);
}
