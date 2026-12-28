using Engine.Runtime.Storage;

namespace Engine.Storage.Stores;

internal sealed class SqlCounterStore(SqlScope scope) : ICounterStore
{
    public async Task<long> NextAsync(string name, CancellationToken cancel)
    {
        var next = await scope.Session.QueryAsync(
            """
            INSERT INTO counters (business_id, site_id, name, value) VALUES (@business, @site, @name, 1)
            ON CONFLICT (business_id, site_id, name) DO UPDATE SET value = counters.value + 1
            RETURNING value
            """,
            r => r.GetInt64(0), cancel, ("business", scope.BusinessId), ("site", scope.SiteId), ("name", name)).ConfigureAwait(false);
        return next.Single();
    }
}
