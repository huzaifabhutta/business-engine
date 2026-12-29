using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Requests;

/// <summary>Carries out <see cref="ReceiveRequests"/>.</summary>
public sealed class ReceiveRequestsHandler : ProgramCommandHandler<ReceiveRequests, int>
{
    /// <inheritdoc/>
    protected override async Task<int> HandleAsync(ReceiveRequests command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var known = (await transaction.Waiting.ReadAsync(cancel).ConfigureAwait(false)).ToDictionary(w => w.Listed.Content.OrderId);
        var (added, placed) = (0, 0);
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
                if (await RequestPlacing.TryAcceptAsync(listed, moment, transaction, cancel).ConfigureAwait(false) is { } accepted)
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

        await transaction.Audit.AddAsync(moment.Context, "requests.received", null, new { added, placed, ended = known.Count }, cancel).ConfigureAwait(false);
        return placed;
    }
}
