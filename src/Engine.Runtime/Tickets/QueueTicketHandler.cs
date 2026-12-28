using Engine.Contracts.Security;
using Engine.Contracts.Tickets;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Tickets;

/// <summary>Carries out <see cref="QueueTicket"/>.</summary>
/// <param name="ids">Gives new IDs.</param>
public sealed class QueueTicketHandler(IIdSource ids) : CommandHandler<QueueTicket, Guid>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.Sell;

    /// <inheritdoc/>
    protected override async Task<Guid> HandleAsync(
        QueueTicket command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (string.IsNullOrWhiteSpace(command.Destination)) throw new RefusedException("ticket.destination-missing", "A ticket needs a destination.");
        if (command.Lines.Count == 0) throw new RefusedException("ticket.empty", "The ticket has no lines.");

        var ticket = new Ticket(ids.Create(), command, TicketState.Waiting, moment.Time, moment.Operator.UserId);
        await transaction.Tickets.SaveAsync(ticket, cancel).ConfigureAwait(false);
        await transaction.Events.AddAsync("ticket.queued", moment, ticket, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(
            moment.Context, "ticket.queued", ticket.TicketId, new { command.Destination, command.Title }, cancel).ConfigureAwait(false);
        return ticket.TicketId;
    }
}
