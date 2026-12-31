using Engine.Contracts.Approvals;
using Engine.Contracts.Calls;
using Engine.Contracts.Security;
using Engine.Runtime.Approvals;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Requests;

/// <summary>Reads for customers and for the programs of sites. Nobody is signed in, so whoever asks decides what may be shown.</summary>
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
        businessId, siteId, transaction => transaction.Requests.TakesOrdersAsync(time.GetUtcNow(), cancel), cancel);

    /// <summary>Reads who waits for the staff of a site.</summary>
    /// <param name="businessId">The business.</param>
    /// <param name="siteId">The site.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The calls, the longest wait first.</returns>
    public Task<IReadOnlyList<CustomerCall>> ReadCallsAsync(Guid businessId, Guid siteId, CancellationToken cancel) => ReadAsync<IReadOnlyList<CustomerCall>>(
        businessId, siteId,
        async transaction => [.. (await transaction.Calls.ReadAsync(time.GetUtcNow(), cancel).ConfigureAwait(false)).Where(c => !c.IsEnded).Select(c => c.Call)], cancel);

    /// <summary>Reads what the owners said to questions that wait at a site. When none of them can sign in over the internet, the site hears that at once.</summary>
    /// <param name="businessId">The business.</param>
    /// <param name="siteId">The site.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The answers.</returns>
    public Task<IReadOnlyList<OwnerAnswer>> ReadOwnerAnswersAsync(Guid businessId, Guid siteId, CancellationToken cancel) => ReadAsync<IReadOnlyList<OwnerAnswer>>(
        businessId, siteId,
        async transaction =>
        {
            var waiting = await transaction.Questions.ReadWaitingAsync(cancel).ConfigureAwait(false);
            if (waiting.Count == 0) return [];
            var owners = (await transaction.Settings.FindLatestAsync(cancel).ConfigureAwait(false))?.Staff.Where(s => s.Role == StaffRole.Owner) ?? [];
            foreach (var owner in owners)
            {
                if (await transaction.Online.FindAccountAsync(owner.UserId, cancel).ConfigureAwait(false) is not null)
                    return await transaction.Questions.ReadAnswersAsync(cancel).ConfigureAwait(false);
            }

            return [.. waiting.Select(q => new OwnerAnswer(q.Content.QuestionId, OwnerQuestionState.NobodyThere, Guid.Empty, string.Empty))];
        },
        cancel);

    private async Task<T> ReadAsync<T>(Guid businessId, Guid siteId, Func<IEngineTransaction, Task<T>> read, CancellationToken cancel)
    {
        var transaction = await database.BeginReadAsync(businessId, siteId, cancel).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false)) return await read(transaction).ConfigureAwait(false);
    }
}
