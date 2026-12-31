using Engine.Contracts.Calls;
using Engine.Runtime.Approvals;
using Engine.Runtime.Commands;
using Engine.Runtime.Licences;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Requests;

/// <summary>Carries out <see cref="ReceiveRequests"/>.</summary>
/// <param name="licences">Checks whether something new may begin, or null if this program asks for no licence.</param>
public sealed class ReceiveRequestsHandler(LicenceGuard? licences) : ProgramCommandHandler<ReceiveRequests, int>
{
    /// <inheritdoc/>
    protected override async Task<int> HandleAsync(ReceiveRequests command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var known = (await transaction.Waiting.ReadAsync(cancel).ConfigureAwait(false)).ToDictionary(w => w.Listed.Content.OrderId);
        var (added, placed) = (0, 0);

        // Without a licence, the staff hear why when they want to accept one.
        var mayBegin = licences is null || (await licences.ReadAsync(moment, transaction, cancel).ConfigureAwait(false)).MayBegin;
        foreach (var listed in command.Requests)
        {
            var id = listed.Content.OrderId;
            var waiting = known.GetValueOrDefault(id);
            if (!listed.IsAccepted)
            {
                known.Remove(id);
                if (waiting is not null) continue;
                await transaction.Waiting.AddAsync(listed, cancel).ConfigureAwait(false);
                await transaction.Events.AddAsync("request.received", moment, listed, cancel).ConfigureAwait(false);
                if (mayBegin && await RequestPlacing.TryAcceptAsync(listed, moment, transaction, cancel).ConfigureAwait(false) is { } accepted)
                {
                    await transaction.Waiting.SaveAnswerAsync(accepted.Answer, accepted.UserId, cancel).ConfigureAwait(false);
                    await transaction.Events.AddAsync("request.answered", moment, accepted.Answer, cancel).ConfigureAwait(false);
                    await transaction.Audit.AddAsync(
                        moment.Context, "request.answered", id, new { accepted.Answer.IsAccepted, acceptedBefore = accepted.UserId }, cancel).ConfigureAwait(false);
                }

                added++;
            }
            else if (await transaction.Orders.FindAsync(id, cancel).ConfigureAwait(false) is null)
            {
                await RequestPlacing.PlaceAsync(listed, waiting?.UserId, moment, transaction, cancel).ConfigureAwait(false);
                placed++;
            }
        }

        // They became orders now, or the cloud ended them: refused, withdrawn, or too late.
        foreach (var id in known.Keys)
        {
            await transaction.Waiting.RemoveAsync(id, cancel).ConfigureAwait(false);
            await transaction.Events.AddAsync("request.ended", moment, new { orderId = id }, cancel).ConfigureAwait(false);
        }

        await ReceiveCallsAsync(command.Calls, moment, transaction, cancel).ConfigureAwait(false);
        var approved = await OwnerQuestions.ReceiveAsync(command.OwnerAnswers, moment, transaction, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(
            moment.Context, "requests.received", null, new { added, placed, ended = known.Count, calls = command.Calls.Count, approved }, cancel).ConfigureAwait(false);
        return placed;
    }

    private static async Task ReceiveCallsAsync(IReadOnlyList<CustomerCall> calls, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var known = (await transaction.Calls.ReadAsync(DateTimeOffset.MinValue, cancel).ConfigureAwait(false)).ToDictionary(c => c.Call.CallId);
        foreach (var call in calls)
        {
            if (known.Remove(call.CallId)) continue;
            await transaction.Calls.AddAsync(call, cancel).ConfigureAwait(false);
            await transaction.Events.AddAsync("call.received", moment, call, cancel).ConfigureAwait(false);
        }

        // The cloud knows now that somebody took care of them, or nobody did for too long.
        foreach (var (id, call) in known)
        {
            await transaction.Calls.RemoveAsync(id, cancel).ConfigureAwait(false);
            if (!call.IsEnded) await transaction.Events.AddAsync("call.ended", moment, new { callId = id }, cancel).ConfigureAwait(false);
        }
    }
}
