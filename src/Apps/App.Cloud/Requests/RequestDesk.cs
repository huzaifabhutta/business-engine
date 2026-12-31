using App.Web;
using Engine.Contracts.Calls;
using Engine.Contracts.Commands;
using Engine.Contracts.Orders;
using Engine.Runtime.Calls;
using Engine.Runtime.Requests;
using Engine.Storage.Sync;

namespace App.Cloud.Requests;

/// <summary>Where customers and sites meet: takes orders for a site, and tells each side what the other one did.</summary>
/// <param name="inbox">What waits for the sites.</param>
/// <param name="reader">Reads for customers.</param>
/// <param name="api">Carries out the commands, and tells when something changed.</param>
/// <param name="time">The clock.</param>
/// <param name="hold">How long a site waits for news before it gets an answer without any.</param>
internal sealed class RequestDesk(CloudRequests inbox, RequestReader reader, EngineApi api, TimeProvider time, TimeSpan hold)
{
    /// <summary>Asks a site to make an order.</summary>
    /// <returns>Until when it can answer.</returns>
    /// <exception cref="CommandRefusedException">The site is closed, or cannot make this.</exception>
    public Task<DateTimeOffset> RequestAsync(Guid businessId, Guid siteId, OrderDraft order, CancellationToken cancel) =>
        SendAsync(new RequestOrder(order), businessId, siteId, cancel);

    /// <summary>Asks a site to make what a customer chose on their own phone.</summary>
    /// <returns>Until when it can answer.</returns>
    /// <exception cref="CommandRefusedException">The site is closed, cannot make this, or has other prices now.</exception>
    public Task<DateTimeOffset> ChooseAsync(Guid businessId, Guid siteId, RequestChoices choices, CancellationToken cancel) => SendAsync(choices, businessId, siteId, cancel);

    /// <summary>The customer does not want it any more.</summary>
    /// <returns>What became of it. The site may have been faster.</returns>
    public Task<RequestState> WithdrawAsync(Guid businessId, Guid siteId, WithdrawRequest withdrawal, CancellationToken cancel) =>
        SendAsync(withdrawal, businessId, siteId, cancel);

    /// <summary>Calls the staff of a site.</summary>
    /// <returns>The call, or the one that waits there already.</returns>
    /// <exception cref="CommandRefusedException">The site is closed.</exception>
    public Task<CustomerCall> CallAsync(Guid businessId, Guid siteId, CallStaff call, CancellationToken cancel) => SendAsync(call, businessId, siteId, cancel);

    /// <summary>What the customer sees of their order, or null if there is no such order.</summary>
    public Task<RequestStatus?> FindAsync(Guid businessId, Guid siteId, Guid orderId, CancellationToken cancel) => reader.FindAsync(businessId, siteId, orderId, cancel);

    /// <summary>Whether a site takes orders at the moment.</summary>
    public Task<bool> IsOpenAsync(Guid businessId, Guid siteId, CancellationToken cancel) => reader.IsOpenAsync(businessId, siteId, cancel);

    /// <summary>Answers the question of a site, as soon as there is something new for it.</summary>
    /// <param name="site">The site. Its key was checked.</param>
    /// <param name="question">What it says and knows.</param>
    /// <param name="cancel">The site does not wait any more.</param>
    /// <returns>Everything that concerns it now.</returns>
    public async Task<RequestList> AnswerAsync(SyncIdentity site, RequestQuestion question, CancellationToken cancel)
    {
        if (question.Answers.Count > 0) await SendAsync(new AnswerRequests(question.Answers), site.BusinessId, site.SiteId, cancel).ConfigureAwait(false);
        if (question.EndedCalls.Count > 0) await SendAsync(new EndCalls(question.EndedCalls), site.BusinessId, site.SiteId, cancel).ConfigureAwait(false);

        // How long somebody waits is real time, also where the clock of the business is not.
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        var end = Task.Delay(hold, stop.Token);
        try
        {
            while (true)
            {
                // Taken before reading, so that nothing in between is missed.
                var change = api.NextChangeAsync(site.SiteId);
                var requests = await inbox.ReadAsync(site, cancel).ConfigureAwait(false);
                var calls = await reader.ReadCallsAsync(site.BusinessId, site.SiteId, cancel).ConfigureAwait(false);
                var answers = await reader.ReadOwnerAnswersAsync(site.BusinessId, site.SiteId, cancel).ConfigureAwait(false);
                var list = RequestList.Create(requests, calls, answers);
                if (list.Version != question.Known || end.IsCompleted) return list;

                // One that nobody answers has to leave the screens of the site too.
                var next = requests.Where(r => r.State == RequestState.Requested).Select(r => r.AnswerBy).Concat(calls.Select(c => c.EndsAt))
                    .Select(end => end - time.GetUtcNow()).DefaultIfEmpty(hold).Min();
                var runsOut = Task.Delay(next > TimeSpan.Zero ? next : TimeSpan.Zero, stop.Token);
                await Task.WhenAny(change, end, runsOut).ConfigureAwait(false);
                cancel.ThrowIfCancellationRequested();
            }
        }
        finally
        {
            await stop.CancelAsync().ConfigureAwait(false);
        }
    }

    // Nobody of the business sends this, so the audit entry has no person.
    private Task<TResult> SendAsync<TResult>(ICommand<TResult> command, Guid businessId, Guid siteId, CancellationToken cancel) =>
        api.Engine.ExecuteAsync(command, new CommandContext(Guid.NewGuid(), businessId, siteId, CloudNode.NodeId, Guid.Empty, time.GetUtcNow()), cancel);
}
