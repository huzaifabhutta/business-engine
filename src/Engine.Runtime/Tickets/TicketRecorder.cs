using Engine.Contracts.Tickets;
using Engine.Core.Refusals;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Tickets;

/// <summary>Puts a ticket in the queue, whoever made it.</summary>
internal static class TicketRecorder
{
    public static async Task<Ticket> AddAsync(QueueTicket content, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (string.IsNullOrWhiteSpace(content.Destination)) throw new RefusedException("ticket.destination-missing", "A ticket needs a destination.");
        if (content.Lines.Count == 0) throw new RefusedException("ticket.empty", "The ticket has no lines.");

        var ticket = await transaction.Tickets.AddAsync(content, moment.Time, moment.Operator.UserId, cancel).ConfigureAwait(false);
        await transaction.Events.AddAsync("ticket.queued", moment, ticket, cancel).ConfigureAwait(false);
        return ticket;
    }
}
