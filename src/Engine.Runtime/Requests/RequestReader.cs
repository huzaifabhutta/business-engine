using Engine.Runtime.Storage;

namespace Engine.Runtime.Requests;

/// <summary>Reads for a customer. Nobody is signed in, so it only gives what the customer who knows the order may see.</summary>
/// <param name="database">The database of the cloud.</param>
/// <param name="time">The clock.</param>
public sealed class RequestReader(IEngineDatabase database, TimeProvider time)
{
    /// <summary>Finds out what became of a request.</summary>
    /// <param name="businessId">The business.</param>
    /// <param name="siteId">The site.</param>
    /// <param name="orderId">The order.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The status, or null if this site was never asked for it.</returns>
    public Task<RequestStatus?> FindAsync(Guid businessId, Guid siteId, Guid orderId, CancellationToken cancel) => ReadAsync(
        businessId, siteId,
        async transaction =>
        {
            if (await transaction.Requests.FindAsync(orderId, cancel).ConfigureAwait(false) is not { } request) return null;
            var order = await transaction.Orders.FindAsync(orderId, cancel).ConfigureAwait(false);
            return new RequestStatus(request.StateAt(time.GetUtcNow()), request.AnswerBy, request.Reason, order?.Status);
        },
        cancel);

    /// <summary>Finds out whether a site takes orders over the internet at the moment.</summary>
    /// <param name="businessId">The business.</param>
    /// <param name="siteId">The site.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>False if it has had no contact for a while.</returns>
    public Task<bool> IsOpenAsync(Guid businessId, Guid siteId, CancellationToken cancel) => ReadAsync(
        businessId, siteId, transaction => transaction.Requests.IsOpenAsync(time.GetUtcNow(), cancel), cancel);

    private async Task<T> ReadAsync<T>(Guid businessId, Guid siteId, Func<IEngineTransaction, Task<T>> read, CancellationToken cancel)
    {
        var transaction = await database.BeginReadAsync(businessId, siteId, cancel).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false)) return await read(transaction).ConfigureAwait(false);
    }
}
