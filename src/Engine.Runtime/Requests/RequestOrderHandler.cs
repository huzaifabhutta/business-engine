using Engine.Contracts.Orders;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Orders;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Requests;

/// <summary>Carries out <see cref="RequestOrder"/>.</summary>
public sealed class RequestOrderHandler : ProgramCommandHandler<RequestOrder, DateTimeOffset>
{
    /// <inheritdoc/>
    protected override Task<DateTimeOffset> HandleAsync(RequestOrder command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel) =>
        RequestAsync(command.Order, command.Sender, moment, transaction, cancel);

    /// <summary>Checks an order as the site will, and keeps it for the site.</summary>
    internal static async Task<DateTimeOffset> RequestAsync(OrderDraft content, string? sender, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (!await transaction.Requests.IsOpenAsync(moment.Time, cancel).ConfigureAwait(false))
            throw new RefusedException("request.site-closed", "This place takes no orders over the internet at the moment.");
        if (await transaction.Requests.FindAsync(content.OrderId, cancel).ConfigureAwait(false) is not null
            || await transaction.Orders.FindAsync(content.OrderId, cancel).ConfigureAwait(false) is not null)
        {
            throw new RefusedException("order.exists", "This order was already placed.");
        }

        // Nobody took any money yet, so the site must not believe that somebody did.
        if (content.Advances.Count > 0) throw new RefusedException("request.advance", "An order over the internet cannot be paid in advance.");
        await OrderRecorder.CheckAsync(content, null, moment, transaction, cancel).ConfigureAwait(false);

        var request = new OrderRequest(content, RequestState.Requested, moment.Time, moment.Time + OrderRequest.AnswerWithin, null, null) { Sender = sender };
        await transaction.Requests.AddAsync(request, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(
            moment.Context, "request.added", content.OrderId, new { content.Channel, lines = content.Lines.Count, request.AnswerBy }, cancel).ConfigureAwait(false);
        return request.AnswerBy;
    }
}
