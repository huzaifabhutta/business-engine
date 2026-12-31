using Engine.Contracts.Orders;
using Engine.Contracts.Security;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Requests;

/// <summary>Answers <see cref="ListRequests"/>.</summary>
public sealed class ListRequestsHandler : QueryHandler<ListRequests, IReadOnlyList<RequestInfo>>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.TakeOrders;

    /// <inheritdoc/>
    protected override async Task<IReadOnlyList<RequestInfo>> HandleAsync(
        ListRequests query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel) =>
        [
            .. (await transaction.Waiting.ReadAsync(cancel).ConfigureAwait(false))
                .Select(w => new RequestInfo(w.Listed.Content, w.Listed.RequestedAt, w.Listed.AnswerBy, w.Answer?.IsAccepted)),
        ];
}
