using System.Data.Common;
using Engine.Contracts.Events;
using Engine.Runtime.Storage;
using Engine.Storage.Sql;

namespace Engine.Storage.Stores;

internal sealed class SqlEventLog(SqlScope scope, ICounterStore counters) : IEventLog
{
    private readonly List<EventEnvelope> _added = [];

    public IReadOnlyList<EventEnvelope> Added => _added;

    public async Task<EventEnvelope> AddAsync(NewEvent newEvent, CancellationToken cancel)
    {
        var sequence = await counters.NextAsync($"events:{scope.NodeId}", cancel).ConfigureAwait(false);
        var saved = new EventEnvelope(
            scope.Ids.Create(), scope.BusinessId, scope.SiteId, scope.NodeId, sequence, newEvent.Type, newEvent.Version,
            scope.Time.GetUtcNow(), newEvent.BusinessDate, newEvent.PayloadJson);
        await scope.Session.ExecuteAsync(
            """
            INSERT INTO events (node_id, sequence, event_id, business_id, site_id, type, version, occurred_at, business_date, payload_json)
            VALUES (@node, @sequence, @id, @business, @site, @type, @version, @at, @date, @payload)
            """,
            cancel, ("node", saved.NodeId), ("sequence", saved.Sequence), ("id", saved.EventId), ("business", saved.BusinessId),
            ("site", saved.SiteId), ("type", saved.Type), ("version", (long)saved.Version), ("at", SqlText.From(saved.OccurredAt)),
            ("date", SqlText.From(saved.BusinessDate)), ("payload", saved.PayloadJson)).ConfigureAwait(false);
        _added.Add(saved);
        return saved;
    }

    public async Task<IReadOnlyList<EventEnvelope>> ReadAsync(long after, int limit, CancellationToken cancel) =>
        await scope.Session.QueryAsync(
            """
            SELECT event_id, business_id, site_id, node_id, sequence, type, version, occurred_at, business_date, payload_json
            FROM events WHERE business_id = @business AND site_id = @site AND node_id = @node AND sequence > @after
            ORDER BY sequence LIMIT @limit
            """,
            Read, cancel, ("business", scope.BusinessId), ("site", scope.SiteId), ("node", scope.NodeId), ("after", after), ("limit", (long)limit)).ConfigureAwait(false);

    public async Task<(Guid NodeId, long Sequence)> FindLatestAsync(CancellationToken cancel) => (scope.NodeId, (await scope.Session.QueryAsync(
        "SELECT sequence FROM events WHERE business_id = @business AND site_id = @site AND node_id = @node ORDER BY sequence DESC LIMIT 1",
        r => r.GetInt64(0), cancel, ("business", scope.BusinessId), ("site", scope.SiteId), ("node", scope.NodeId)).ConfigureAwait(false)).SingleOrDefault());

    private static EventEnvelope Read(DbDataReader r) => new(
        r.GetGuid(0), r.GetGuid(1), r.GetGuid(2), r.GetGuid(3), r.GetInt64(4), r.GetString(5), (int)r.GetInt64(6),
        SqlText.ToTime(r.GetString(7)), SqlText.ToDate(r.GetString(8)), r.GetString(9));
}
