using Engine.Contracts.Security;
using Engine.Contracts.Tickets;
using Engine.Runtime.Commands;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Tickets;

/// <summary>Carries out <see cref="QueueTicket"/>.</summary>
public sealed class QueueTicketHandler : CommandHandler<QueueTicket, Guid>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.Sell;

    /// <inheritdoc/>
    protected override async Task<Guid> HandleAsync(
        QueueTicket command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var ticket = await TicketRecorder.AddAsync(command, moment, transaction, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(
            moment.Context, "ticket.queued", ticket.TicketId, new { command.Destination, command.Title }, cancel).ConfigureAwait(false);
        return ticket.TicketId;
    }
}
