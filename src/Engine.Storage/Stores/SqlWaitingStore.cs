using System.Data.Common;
using System.Text.Json;
using Engine.Contracts.Orders;
using Engine.Runtime.Json;
using Engine.Runtime.Requests;
using Engine.Runtime.Storage;
using Engine.Storage.Sql;

namespace Engine.Storage.Stores;

internal sealed class SqlWaitingStore(SqlScope scope) : IWaitingStore
{
    private const string OfThisSite = "business_id = @business AND site_id = @site";

    public async Task<IReadOnlyList<WaitingRequest>> ReadAsync(CancellationToken cancel) => await scope.Session.QueryAsync(
        $"SELECT order_json, requested_at, answer_by, is_accepted, reason, user_id FROM waiting_requests WHERE {OfThisSite} ORDER BY requested_at, order_id",
        Read, cancel, WithSite()).ConfigureAwait(false);

    public Task AddAsync(ListedRequest listed, CancellationToken cancel) => scope.Session.ExecuteAsync(
        "INSERT INTO waiting_requests (order_id, business_id, site_id, requested_at, answer_by, order_json) VALUES (@id, @business, @site, @requested, @by, @json)",
        cancel, WithSite(
            ("id", listed.Content.OrderId), ("requested", SqlText.From(listed.RequestedAt)), ("by", SqlText.From(listed.AnswerBy)),
            ("json", JsonSerializer.Serialize(listed.Content, EngineJson.Options))));

    public Task SaveAnswerAsync(RequestAnswer answer, Guid userId, CancellationToken cancel) => scope.Session.ExecuteAsync(
        $"UPDATE waiting_requests SET is_accepted = @accepted, reason = @reason, user_id = @user WHERE {OfThisSite} AND order_id = @id",
        cancel, WithSite(("id", answer.OrderId), ("accepted", answer.IsAccepted ? 1L : 0L), ("reason", answer.Reason), ("user", userId)));

    public Task RemoveAsync(Guid orderId, CancellationToken cancel) =>
        scope.Session.ExecuteAsync($"DELETE FROM waiting_requests WHERE {OfThisSite} AND order_id = @id", cancel, WithSite(("id", orderId)));

    private static WaitingRequest Read(DbDataReader row)
    {
        var content = JsonSerializer.Deserialize<OrderDraft>(row.GetString(0), EngineJson.Options)!;
        var listed = new ListedRequest(content, SqlText.ToTime(row.GetString(1)), SqlText.ToTime(row.GetString(2)), IsAccepted: false);
        return new WaitingRequest(
            listed, row.IsDBNull(3) ? null : new RequestAnswer(content.OrderId, row.GetInt64(3) == 1, row.GetStringOrNull(4)), row.GetGuidOrNull(5));
    }

    private (string, object?)[] WithSite(params (string, object?)[] values) => [("business", scope.BusinessId), ("site", scope.SiteId), .. values];
}
