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
            if (counts) counted++;
        }

        return counted;
    }
}
