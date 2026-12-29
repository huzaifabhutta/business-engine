using Engine.Contracts.Calls;
using Engine.Runtime.Calls;

namespace Engine.Runtime.Storage;

/// <summary>Customers who called the staff. The cloud has the list, and a site has a copy of it until the cloud knows that a call has ended.</summary>
public interface ICallStore
{
    /// <summary>Reads the calls whose time ends after a moment, also those that somebody took care of.</summary>
    /// <param name="since">The moment.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The calls, the longest wait first.</returns>
    Task<IReadOnlyList<KnownCall>> ReadAsync(DateTimeOffset since, CancellationToken cancel);

    /// <summary>Adds a call.</summary>
    /// <param name="added">The call.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when it is saved.</returns>
    Task AddAsync(CustomerCall added, CancellationToken cancel);

    /// <summary>Notes that somebody takes care of a call.</summary>
    /// <param name="callId">The call.</param>
    /// <param name="now">The time.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>False if it had ended already.</returns>
    Task<bool> EndAsync(Guid callId, DateTimeOffset now, CancellationToken cancel);

    /// <summary>Forgets a call that the cloud does not tell of any more.</summary>
    /// <param name="callId">The call.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when it is gone.</returns>
    Task RemoveAsync(Guid callId, CancellationToken cancel);
}
