using Engine.Runtime.Requests;

namespace Engine.Runtime.Storage;

/// <summary>Orders from the internet that the site has not taken over yet. Only a site uses it, because the cloud has them all.</summary>
public interface IWaitingStore
{
    /// <summary>Reads all of them.</summary>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The requests, the oldest first.</returns>
    Task<IReadOnlyList<WaitingRequest>> ReadAsync(CancellationToken cancel);

    /// <summary>Adds one that nobody answered yet.</summary>
    /// <param name="listed">What the cloud told.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when it is saved.</returns>
    Task AddAsync(ListedRequest listed, CancellationToken cancel);

    /// <summary>Notes what the staff said.</summary>
    /// <param name="answer">The answer.</param>
    /// <param name="userId">Who gave it.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when it is saved.</returns>
    Task SaveAnswerAsync(RequestAnswer answer, Guid userId, CancellationToken cancel);

    /// <summary>Forgets one that has ended.</summary>
    /// <param name="orderId">The order.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when it is gone.</returns>
    Task RemoveAsync(Guid orderId, CancellationToken cancel);
}
