using System.Text.Json;
using Engine.Contracts.Calls;
using Engine.Runtime.Calls;
using Engine.Runtime.Json;
using Engine.Runtime.Storage;
using Engine.Storage.Sql;

namespace Engine.Storage.Stores;

internal sealed class SqlCallStore(SqlScope scope) : ICallStore
{
    private const string OfThisSite = "business_id = @business AND site_id = @site";

    public async Task<IReadOnlyList<KnownCall>> ReadAsync(DateTimeOffset since, CancellationToken cancel) => await scope.Session.QueryAsync(
        $"SELECT call_json, ended_at FROM customer_calls WHERE {OfThisSite} AND ends_at > @since ORDER BY called_at, call_id",
        row => new KnownCall(JsonSerializer.Deserialize<CustomerCall>(row.GetString(0), EngineJson.Options)!, !row.IsDBNull(1)), cancel,
        WithSite(("since", SqlText.From(since)))).ConfigureAwait(false);

    public Task AddAsync(CustomerCall added, CancellationToken cancel) => scope.Session.ExecuteAsync(
        "INSERT INTO customer_calls (call_id, business_id, site_id, called_at, ends_at, call_json) VALUES (@id, @business, @site, @called, @ends, @json)",
        cancel, WithSite(
            ("id", added.CallId), ("called", SqlText.From(added.CalledAt)), ("ends", SqlText.From(added.EndsAt)), ("json", JsonSerializer.Serialize(added, EngineJson.Options))));

    public async Task<bool> EndAsync(Guid callId, DateTimeOffset now, CancellationToken cancel) => await scope.Session.ExecuteAsync(
        $"UPDATE customer_calls SET ended_at = @now WHERE {OfThisSite} AND call_id = @id AND ended_at IS NULL",
        cancel, WithSite(("id", callId), ("now", SqlText.From(now)))).ConfigureAwait(false) == 1;

    public Task RemoveAsync(Guid callId, CancellationToken cancel) =>
        scope.Session.ExecuteAsync($"DELETE FROM customer_calls WHERE {OfThisSite} AND call_id = @id", cancel, WithSite(("id", callId)));

    private (string, object?)[] WithSite(params (string, object?)[] values) => [("business", scope.BusinessId), ("site", scope.SiteId), .. values];
}
