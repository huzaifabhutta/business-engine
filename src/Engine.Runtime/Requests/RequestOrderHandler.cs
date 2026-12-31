using Engine.Contracts.Calls;
using Engine.Contracts.Orders;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Orders;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Requests;

/// <summary>Carries out <see cref="RequestOrder"/>.</summary>
/// <param name="ids">Gives notices for the staff their IDs.</param>
public sealed class RequestOrderHandler(IIdSource ids) : ProgramCommandHandler<RequestOrder, DateTimeOffset>
{
    /// <summary>A notice of a module stays until somebody takes care of it, and not only for as long as a customer would wait.</summary>
    private static readonly TimeSpan LongestNotice = TimeSpan.FromDays(30);

    /// <inheritdoc/>
    protected override Task<DateTimeOffset> HandleAsync(RequestOrder command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel) =>
        RequestAsync(command.Order, command.Sender, ids, moment, transaction, cancel);

    /// <summary>Checks an order as the site will, and keeps it for the site.</summary>
    internal static async Task<DateTimeOffset> RequestAsync(
        OrderDraft content, string? sender, IIdSource ids, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (!await transaction.Requests.TakesOrdersAsync(moment.Time, cancel).ConfigureAwait(false))
            throw new RefusedException("request.site-closed", "This place takes no orders over the internet at the moment.");
        if (await transaction.Requests.FindAsync(content.OrderId, cancel).ConfigureAwait(false) is not null
            || await transaction.Orders.FindAsync(content.OrderId, cancel).ConfigureAwait(false) is not null)
        {
            throw new RefusedException("order.exists", "This order was already placed.");
        }

        // Nobody took any money yet, so the site must not believe that somebody did.
        if (content.Advances.Count > 0) throw new RefusedException("request.advance", "An order over the internet cannot be paid in advance.");
        await OrderRecorder.CheckAsync(content, null, moment, transaction, cancel).ConfigureAwait(false);

        var notices = await LimitAsync(content, sender, moment, transaction, cancel).ConfigureAwait(false);

        var request = new OrderRequest(content, RequestState.Requested, moment.Time, moment.Time + OrderRequest.AnswerWithin, null, null) { Sender = sender };
        await transaction.Requests.AddAsync(request, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(
            moment.Context, "request.added", content.OrderId, new { content.Channel, lines = content.Lines.Count, request.AnswerBy }, cancel).ConfigureAwait(false);
        foreach (var notice in notices)
        {
            var call = new CustomerCall(ids.Create(), notice.Topic, notice.Place, notice.Attributes, moment.Time, moment.Time + LongestNotice);
            await transaction.Calls.AddAsync(call, cancel).ConfigureAwait(false);
            await transaction.Audit.AddAsync(moment.Context, "call.added", call.CallId, new { call.Topic, call.Place, isRepeat = false }, cancel).ConfigureAwait(false);
        }

        return request.AnswerBy;
    }

    private static async Task<IReadOnlyList<StaffNotice>> LimitAsync(
        OrderDraft content, string? sender, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var waiting = await transaction.Requests.ReadWaitingAsync(moment.Time, cancel).ConfigureAwait(false);
        var calls = await transaction.Calls.ReadAsync(moment.Time, cancel).ConfigureAwait(false);
        var queue = new WaitingForStaff(
            [.. waiting.Select(w => new WaitingOrder(w.Content, sender is not null && w.Sender == sender))], [.. calls.Where(c => !c.IsEnded).Select(c => c.Call)]);
        return await moment.Modules.LimitRequestAsync(content, queue, moment, transaction, cancel).ConfigureAwait(false);
    }
}
