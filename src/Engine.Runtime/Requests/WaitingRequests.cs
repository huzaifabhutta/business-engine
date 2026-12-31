using Engine.Runtime.Storage;

namespace Engine.Runtime.Requests;

/// <summary>What the program of a site has to know before it asks the cloud, and after.</summary>
/// <param name="database">The database of the site.</param>
/// <param name="businessId">The business.</param>
/// <param name="siteId">The site.</param>
public sealed class WaitingRequests(IEngineDatabase database, Guid businessId, Guid siteId)
{
    /// <summary>Reads the answers that the cloud has not confirmed.</summary>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The answers.</returns>
    public Task<IReadOnlyList<RequestAnswer>> ReadAnswersAsync(CancellationToken cancel) => ReadAsync<IReadOnlyList<RequestAnswer>>(
        async transaction => [.. (await transaction.Waiting.ReadAsync(cancel).ConfigureAwait(false)).Select(w => w.Answer).OfType<RequestAnswer>()], cancel);

    /// <summary>Reads the calls that the staff took care of, and which the cloud still lists.</summary>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The IDs of the calls.</returns>
    public Task<IReadOnlyList<Guid>> ReadEndedCallsAsync(CancellationToken cancel) => ReadAsync<IReadOnlyList<Guid>>(
        async transaction => [.. (await transaction.Calls.ReadAsync(DateTimeOffset.MinValue, cancel).ConfigureAwait(false)).Where(c => c.IsEnded).Select(c => c.Call.CallId)],
        cancel);

    /// <summary>Finds out whether a list of the cloud changes anything here.</summary>
    /// <param name="list">The list.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>False if everything of it is known.</returns>
    public Task<bool> IsNewsAsync(RequestList list, CancellationToken cancel) => ReadAsync(
        async transaction =>
        {
            var known = (await transaction.Waiting.ReadAsync(cancel).ConfigureAwait(false)).Select(w => w.Listed.Content.OrderId).ToHashSet();
            if (!known.SetEquals(list.Requests.Where(r => !r.IsAccepted).Select(r => r.Content.OrderId))) return true;
            var calls = (await transaction.Calls.ReadAsync(DateTimeOffset.MinValue, cancel).ConfigureAwait(false)).Select(c => c.Call.CallId).ToHashSet();
            if (!calls.SetEquals(list.Calls.Select(c => c.CallId))) return true;
            var questions = (await transaction.Questions.ReadWaitingAsync(cancel).ConfigureAwait(false)).Select(q => q.Content.QuestionId).ToHashSet();
            if (list.OwnerAnswers.Any(a => questions.Contains(a.QuestionId))) return true;
            foreach (var accepted in list.Requests.Where(r => r.IsAccepted))
            {
                if (await transaction.Orders.FindAsync(accepted.Content.OrderId, cancel).ConfigureAwait(false) is null) return true;
            }

            return false;
        },
        cancel);

    private async Task<T> ReadAsync<T>(Func<IEngineTransaction, Task<T>> read, CancellationToken cancel)
    {
        var transaction = await database.BeginReadAsync(businessId, siteId, cancel).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false)) return await read(transaction).ConfigureAwait(false);
    }
}
