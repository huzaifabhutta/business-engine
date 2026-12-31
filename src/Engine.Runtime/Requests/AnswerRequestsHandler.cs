using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Requests;

/// <summary>Carries out <see cref="AnswerRequests"/>.</summary>
public sealed class AnswerRequestsHandler : ProgramCommandHandler<AnswerRequests, int>
{
    /// <inheritdoc/>
    protected override async Task<int> HandleAsync(AnswerRequests command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var counted = 0;
        foreach (var answer in command.Answers)
        {
            var state = answer.IsAccepted ? RequestState.Accepted : RequestState.Refused;
            var counts = await transaction.Requests.EndAsync(answer.OrderId, state, answer.Reason, moment.Time, cancel).ConfigureAwait(false);
            await transaction.Audit.AddAsync(moment.Context, "request.answered", answer.OrderId, new { state, answer.Reason, counts }, cancel).ConfigureAwait(false);
            if (!counts) continue;
            counted++;
            if (answer.IsAccepted) await SettleAsync(answer.OrderId, moment, transaction, cancel).ConfigureAwait(false);
        }

        return counted;
    }

    /// <summary>Whoever accepted an order has looked at the place. What a module told the staff about it can go.</summary>
    private static async Task SettleAsync(Guid orderId, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (await transaction.Requests.FindAsync(orderId, cancel).ConfigureAwait(false) is not { } accepted) return;
        foreach (var known in (await transaction.Calls.ReadAsync(moment.Time, cancel).ConfigureAwait(false)).Where(c => !c.IsEnded))
        {
            if (!await moment.Modules.IsSettledAsync(known.Call, accepted.Content, moment, transaction, cancel).ConfigureAwait(false)) continue;
            await transaction.Calls.EndAsync(known.Call.CallId, moment.Time, cancel).ConfigureAwait(false);
            await transaction.Audit.AddAsync(moment.Context, "calls.ended", known.Call.CallId, new { known.Call.Topic, acceptedOrder = orderId }, cancel).ConfigureAwait(false);
        }
    }
}
