using Engine.Contracts.Orders;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Licences;
using Engine.Runtime.Orders;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Requests;

/// <summary>Carries out <see cref="AnswerRequest"/>.</summary>
/// <param name="licences">Checks whether something new may begin, or null if this program asks for no licence.</param>
public sealed class AnswerRequestHandler(LicenceGuard? licences) : CommandHandler<AnswerRequest, bool>
{
    /// <summary>The longest reason, so that it fits on the phone of the customer.</summary>
    private const int LongestReason = 200;

    /// <inheritdoc/>
    public override string Permission => EnginePermissions.TakeOrders;

    /// <inheritdoc/>
    protected override async Task<bool> HandleAsync(AnswerRequest command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var waiting = (await transaction.Waiting.ReadAsync(cancel).ConfigureAwait(false)).FirstOrDefault(w => w.Listed.Content.OrderId == command.OrderId)
            ?? throw new RefusedException("request.ended", "This order is no longer waiting for an answer.");
        if (waiting.Answer is not null) throw new RefusedException("request.answered", "Somebody has already answered this order.");
        if (command.IsAccepted)
        {
            if (licences is not null) await licences.RequireAsync(moment, transaction, cancel).ConfigureAwait(false);
            await OrderRecorder.CheckAsync(waiting.Listed.Content, null, moment, transaction, cancel).ConfigureAwait(false);
        }
        else if (string.IsNullOrWhiteSpace(command.Reason))
        {
            throw new RefusedException("order.reason-missing", "Give a reason.");
        }

        if (command.Reason?.Length > LongestReason) throw new RefusedException("request.reason-long", "The reason is too long.");

        var answer = new RequestAnswer(command.OrderId, command.IsAccepted, command.IsAccepted ? null : command.Reason!.Trim());
        await transaction.Waiting.SaveAnswerAsync(answer, moment.Operator.UserId, cancel).ConfigureAwait(false);
        await transaction.Events.AddAsync("request.answered", moment, answer, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(moment.Context, "request.answered", command.OrderId, new { answer.IsAccepted, answer.Reason }, cancel).ConfigureAwait(false);
        return true;
    }
}
