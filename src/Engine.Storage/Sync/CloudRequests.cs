using Engine.Runtime.Requests;
using Engine.Storage.Sql;
using Engine.Storage.Stores;

namespace Engine.Storage.Sync;

/// <summary>Tells the sites which orders from the internet concern them. That a site asks proves that it has contact.</summary>
/// <param name="database">The database of the cloud.</param>
/// <param name="time">The clock.</param>
public sealed class CloudRequests(PostgresDatabase database, TimeProvider time)
{
    private const string OfThisSite = "business_id = @business AND site_id = @site";

    /// <summary>
    /// Notes the contact, and reads what concerns the site: requests that it can answer, and accepted ones until the cloud has the order that the
    /// site made of it.
    /// </summary>
    /// <param name="site">The site. Its key was checked.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>The requests, the oldest first.</returns>
    public Task<IReadOnlyList<OrderRequest>> ReadAsync(SyncIdentity site, CancellationToken cancel) => database.WriteAsync(
        site.BusinessId, site.SiteId,
        async session =>
        {
            (string, object?)[] now = [("business", site.BusinessId), ("site", site.SiteId), ("now", SqlText.From(time.GetUtcNow()))];
            await session.ExecuteAsync($"UPDATE sync_sites SET asked_at = @now WHERE {OfThisSite}", cancel, now).ConfigureAwait(false);

            // Otherwise all accepted ones of the last years would be looked at each time.
            await session.ExecuteAsync(
                $"""
                UPDATE order_requests SET is_open = 0 WHERE {OfThisSite} AND is_open = 1
                  AND ((state = 'Requested' AND answer_by <= @now)
                    OR (state = 'Accepted' AND EXISTS (SELECT 1 FROM orders o WHERE o.order_id = order_requests.order_id)))
                """,
                cancel, now).ConfigureAwait(false);
            return (IReadOnlyList<OrderRequest>)await session.QueryAsync(
                $"SELECT {SqlRequestStore.Columns} FROM order_requests WHERE {OfThisSite} AND is_open = 1 ORDER BY requested_at, order_id",
                SqlRequestStore.Read, cancel, now[..2]).ConfigureAwait(false);
        },
        cancel);
}
