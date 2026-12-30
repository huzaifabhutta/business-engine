using Engine.Contracts.Sync;
using Engine.Runtime.Storage;
using Engine.Storage.Sql;

namespace Engine.Storage.Stores;

internal sealed class SqlSyncStateStore(SqlScope scope) : ISyncStateStore
{
    public async Task<SyncState> ReadAsync(CancellationToken cancel)
    {
        var states = await scope.Session.QueryAsync(
            """
            SELECT s.last_success_at, s.problem, s.compared_at, s.difference_count,
              (SELECT COUNT(*) FROM outbox o WHERE o.business_id = s.business_id AND o.site_id = s.site_id AND o.number > s.confirmed_number),
              s.settings_version
            FROM sync_state s WHERE s.business_id = @business AND s.site_id = @site
            """,
            r => new SyncState(true, ReadTime(r.GetStringOrNull(0)), r.GetInt64(4), r.GetStringOrNull(1), ReadTime(r.GetStringOrNull(2)), r.GetInt64(3)) { IsManagedOnline = r.GetInt64(5) > 0 },
            cancel, ("business", scope.BusinessId), ("site", scope.SiteId)).ConfigureAwait(false);
        return states.Count == 0 ? new SyncState(false, null, 0, null, null, 0) : states[0];
    }

    private static DateTimeOffset? ReadTime(string? text) => text is null ? null : SqlText.ToTime(text);
}
