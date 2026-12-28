using Engine.Contracts.Security;
using Engine.Contracts.Tickets;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Tickets;

/// <summary>Answers <see cref="ListWaitingTickets"/>.</summary>
public sealed class ListWaitingTicketsHandler : QueryHandler<ListWaitingTickets, IReadOnlyList<TicketInfo>>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.Sell;

    /// <inheritdoc/>
    protected override async Task<IReadOnlyList<TicketInfo>> HandleAsync(
        ListWaitingTickets query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel) =>
        [
            .. (await transaction.Tickets.ReadWaitingAsync(cancel).ConfigureAwait(false))
                .Where(t => query.Destination is null || t.Content.Destination == query.Destination)
                .Select(t => new TicketInfo(t.TicketId, t.Content, t.State, t.QueuedAt)),
        ];
}
