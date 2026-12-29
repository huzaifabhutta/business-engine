using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Requests;

/// <summary>Carries out <see cref="WithdrawRequest"/>.</summary>
public sealed class WithdrawRequestHandler : ProgramCommandHandler<WithdrawRequest, RequestState>
{
    /// <inheritdoc/>
    protected override async Task<RequestState> HandleAsync(WithdrawRequest command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        // Whoever only knows the number of an order cannot end it.
        if (command.Sender is { } sender && (await transaction.Requests.FindAsync(command.OrderId, cancel).ConfigureAwait(false))?.Sender != sender)
            throw new RefusedException("order.unknown", "This order does not exist.");
        var counts = await transaction.Requests.EndAsync(command.OrderId, RequestState.Withdrawn, null, moment.Time, cancel).ConfigureAwait(false);
        var request = await transaction.Requests.FindAsync(command.OrderId, cancel).ConfigureAwait(false)
            ?? throw new RefusedException("order.unknown", "This order does not exist.");
        var state = request.StateAt(moment.Time);
        await transaction.Audit.AddAsync(moment.Context, "request.withdrawn", command.OrderId, new { counts, state }, cancel).ConfigureAwait(false);
        return state;
    }
}
