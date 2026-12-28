using System.Text.Json;
using Engine.Contracts.Tickets;
using Engine.Runtime.Json;
using Engine.Runtime.Storage;
using Engine.Runtime.Tickets;
using Engine.Storage.Sql;

namespace Engine.Storage.Stores;

internal sealed class SqlTicketStore(SqlScope scope) : ITicketStore
{
    public async Task<Ticket> AddAsync(QueueTicket content, DateTimeOffset queuedAt, Guid userId, CancellationToken cancel)
    {
        var ticket = new Ticket(scope.Ids.Create(), content, TicketState.Waiting, queuedAt, userId);
        await SaveAsync(ticket, cancel).ConfigureAwait(false);
        return ticket;
    }

    public Task SaveAsync(Ticket ticket, CancellationToken cancel) => scope.Session.ExecuteAsync(
        """
        INSERT INTO tickets (ticket_id, business_id, site_id, destination, title, lines_json, state, queued_at, user_id)
        VALUES (@id, @business, @site, @destination, @title, @lines, @state, @at, @user)
        ON CONFLICT (ticket_id) DO UPDATE SET state = excluded.state
        """,
        cancel, ("id", ticket.TicketId), ("business", scope.BusinessId), ("site", scope.SiteId), ("destination", ticket.Content.Destination),
        ("title", ticket.Content.Title), ("lines", JsonSerializer.Serialize(ticket.Content.Lines, EngineJson.Options)),
        ("state", ticket.State.ToString()), ("at", SqlText.From(ticket.QueuedAt)), ("user", ticket.UserId));

    public async Task<Ticket?> FindAsync(Guid ticketId, CancellationToken cancel) =>
        (await ReadWhereAsync("ticket_id = @id", cancel, ("id", ticketId)).ConfigureAwait(false)).SingleOrDefault();

    public async Task<IReadOnlyList<Ticket>> ReadWaitingAsync(CancellationToken cancel) =>
        await ReadWhereAsync("state <> 'Printed'", cancel).ConfigureAwait(false);

    private Task<List<Ticket>> ReadWhereAsync(string condition, CancellationToken cancel, params (string, object?)[] values) => scope.Session.QueryAsync(
        $"""
        SELECT ticket_id, destination, title, lines_json, state, queued_at, user_id FROM tickets
        WHERE business_id = @business AND site_id = @site AND {condition} ORDER BY queued_at, ticket_id
        """,
        r => new Ticket(
            r.GetGuid(0), new QueueTicket(r.GetString(1), r.GetString(2), JsonSerializer.Deserialize<List<TicketLine>>(r.GetString(3), EngineJson.Options)!),
            r.GetEnum<TicketState>(4), SqlText.ToTime(r.GetString(5)), r.GetGuid(6)),
        cancel, [("business", scope.BusinessId), ("site", scope.SiteId), .. values]);
}
