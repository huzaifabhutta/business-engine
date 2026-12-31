using Engine.Contracts.Calls;
using Engine.Contracts.Security;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Calls;

/// <summary>Answers <see cref="ListCalls"/>.</summary>
public sealed class ListCallsHandler : QueryHandler<ListCalls, IReadOnlyList<CustomerCall>>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.TakeOrders;

    /// <inheritdoc/>
    protected override async Task<IReadOnlyList<CustomerCall>> HandleAsync(
        ListCalls query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel) =>

        // Only the clock of the cloud says when a call runs out. The one of the site may be wrong.
        [.. (await transaction.Calls.ReadAsync(DateTimeOffset.MinValue, cancel).ConfigureAwait(false)).Where(c => !c.IsEnded).Select(c => c.Call)];
}
