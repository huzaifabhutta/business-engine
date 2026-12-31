using System.Data.Common;
using System.Text.Json;
using Engine.Contracts.Orders;
using Engine.Runtime.Json;
using Engine.Runtime.Requests;
using Engine.Runtime.Storage;
using Engine.Storage.Sql;

namespace Engine.Storage.Stores;

internal sealed class SqlRequestStore(SqlScope scope) : IRequestStore
{
    private const string OfThisSite = "business_id = @business AND site_id = @site";
    internal const string Columns = "order_json, state, requested_at, answer_by, ended_at, reason, sender";

    public async Task<bool> IsOpenAsync(DateTimeOffset now, CancellationToken cancel) => (await scope.Session.QueryAsync(
        $"SELECT 1 FROM sync_sites WHERE {OfThisSite} AND asked_at > @since", _ => 1, cancel, WithSite(("since", SqlText.From(now - OrderRequest.LongestSilence))))
        .ConfigureAwait(false)).Count > 0;

    /// <inheritdoc/>
    public async Task<bool> TakesOrdersAsync(DateTimeOffset now, CancellationToken cancel) => await IsOpenAsync(now, cancel).ConfigureAwait(false)
        && (await scope.Session.QueryAsync(
            $"SELECT 1 FROM issued_licences WHERE {OfThisSite} AND valid_until <= @now", _ => 1, cancel, WithSite(("now", SqlText.From(now)))).ConfigureAwait(false)).Count == 0;

    public Task AddAsync(OrderRequest request, CancellationToken cancel) => scope.Session.ExecuteAsync(
        """
        INSERT INTO order_requests (order_id, business_id, site_id, state, is_open, requested_at, answer_by, order_json, sender)
        VALUES (@id, @business, @site, @state, 1, @requested, @by, @json, @sender)
        """,
        cancel, WithSite(
            ("id", request.Content.OrderId), ("state", request.State.ToString()), ("requested", SqlText.From(request.RequestedAt)),
            ("by", SqlText.From(request.AnswerBy)), ("json", JsonSerializer.Serialize(request.Content, EngineJson.Options)), ("sender", request.Sender)));

    public async Task<OrderRequest?> FindAsync(Guid orderId, CancellationToken cancel) => (await scope.Session.QueryAsync(
        $"SELECT {Columns} FROM order_requests WHERE {OfThisSite} AND order_id = @id", Read, cancel, WithSite(("id", orderId))).ConfigureAwait(false)).SingleOrDefault();

    public async Task<IReadOnlyList<OrderRequest>> ReadOfSenderAsync(string sender, DateTimeOffset since, CancellationToken cancel) => await scope.Session.QueryAsync(
        $"SELECT {Columns} FROM order_requests WHERE {OfThisSite} AND sender = @sender AND requested_at > @since ORDER BY requested_at DESC, order_id",
        Read, cancel, WithSite(("sender", sender), ("since", SqlText.From(since)))).ConfigureAwait(false);

    public async Task<IReadOnlyList<OrderRequest>> ReadWaitingAsync(DateTimeOffset now, CancellationToken cancel) => await scope.Session.QueryAsync(
        $"SELECT {Columns} FROM order_requests WHERE {OfThisSite} AND is_open = 1 AND state = 'Requested' AND answer_by > @now ORDER BY requested_at, order_id",
        Read, cancel, WithSite(("now", SqlText.From(now)))).ConfigureAwait(false);

    public async Task<bool> EndAsync(Guid orderId, RequestState state, string? reason, DateTimeOffset now, CancellationToken cancel) =>
        await scope.Session.ExecuteAsync(
            $"""
            UPDATE order_requests SET state = @state, is_open = @open, ended_at = @now, reason = @reason
            WHERE {OfThisSite} AND order_id = @id AND is_open = 1 AND state = 'Requested' AND answer_by > @now
            """,
            cancel, WithSite(
                ("id", orderId), ("state", state.ToString()), ("open", state == RequestState.Accepted ? 1L : 0L), ("now", SqlText.From(now)), ("reason", reason)))
            .ConfigureAwait(false) == 1;

    internal static OrderRequest Read(DbDataReader row) => new(
        JsonSerializer.Deserialize<OrderDraft>(row.GetString(0), EngineJson.Options)!, Enum.Parse<RequestState>(row.GetString(1)),
        SqlText.ToTime(row.GetString(2)), SqlText.ToTime(row.GetString(3)), row.GetStringOrNull(4) is { } ended ? SqlText.ToTime(ended) : null, row.GetStringOrNull(5))
    {
        Sender = row.GetStringOrNull(6),
    };

    private (string, object?)[] WithSite(params (string, object?)[] values) => [("business", scope.BusinessId), ("site", scope.SiteId), .. values];
}
