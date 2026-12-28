using Engine.Contracts.Commands;
using Engine.Contracts.Tickets;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Tickets;

/// <summary>Carries out <see cref="QueueTicket"/>.</summary>
/// <param name="time">The clock.</param>
/// <param name="ids">Gives new IDs.</param>
public sealed class QueueTicketHandler(TimeProvider time, IIdSource ids) : CommandHandler<QueueTicket, Guid>
{
    /// <inheritdoc/>
    protected override async Task<Guid> HandleAsync(
        QueueTicket command, CommandContext context, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (string.IsNullOrWhiteSpace(command.Destination)) throw new RefusedException("ticket.destination-missing", "A ticket needs a destination.");
        if (command.Lines.Count == 0) throw new RefusedException("ticket.empty", "The ticket has no lines.");

        var moment = await SiteMoment.ReadAsync(time, context, transaction, cancel).ConfigureAwait(false);
        var ticket = new Ticket(ids.Create(), command, TicketState.Waiting, moment.Time, context.UserId);
        await transaction.Tickets.SaveAsync(ticket, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(
            context, "ticket.queued", ticket.TicketId, new { command.Destination, command.Title }, cancel).ConfigureAwait(false);
        return ticket.TicketId;
    }
}
