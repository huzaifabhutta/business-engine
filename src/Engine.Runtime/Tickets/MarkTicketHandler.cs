using Engine.Contracts.Security;
using Engine.Contracts.Tickets;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Tickets;

/// <summary>Carries out <see cref="MarkTicket"/>.</summary>
public sealed class MarkTicketHandler : CommandHandler<MarkTicket, TicketState>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.Sell;

    /// <inheritdoc/>
    protected override async Task<TicketState> HandleAsync(
        MarkTicket command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var ticket = await transaction.Tickets.FindAsync(command.TicketId, cancel).ConfigureAwait(false)
            ?? throw new RefusedException("ticket.unknown", "This ticket does not exist.");

        // Going back would hide that a copy may already be in someone's hands.
        if (command.State <= ticket.State)
            throw new RefusedException("ticket.state-impossible", $"A ticket cannot go from {ticket.State} to {command.State}.");

        await transaction.Tickets.SaveAsync(ticket with { State = command.State }, cancel).ConfigureAwait(false);
        await transaction.Events.AddAsync("ticket.marked", moment, new { ticket.TicketId, command.State }, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(moment.Context, "ticket.marked", ticket.TicketId, new { command.State }, cancel).ConfigureAwait(false);
        return command.State;
    }
}
