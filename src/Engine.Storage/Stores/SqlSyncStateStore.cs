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
        if (states.Count > 0) return states[0];

        // The cloud itself sends nothing. There, a version of the settings says that they are changed online.
        var versions = await scope.Session.QueryAsync(
            "SELECT version FROM settings_versions WHERE business_id = @business", r => r.GetInt64(0), cancel, ("business", scope.BusinessId)).ConfigureAwait(false);
        return new SyncState(false, null, 0, null, null, 0) { IsManagedOnline = versions.Count > 0 };
    }

    private static DateTimeOffset? ReadTime(string? text) => text is null ? null : SqlText.ToTime(text);
}
