using Engine.Contracts.Security;
using Engine.Contracts.Sync;
using Engine.Runtime.Queries;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Sync;

/// <summary>Answers <see cref="ReadSyncState"/>.</summary>
public sealed class ReadSyncStateHandler : QueryHandler<ReadSyncState, SyncState>
{
    /// <inheritdoc/>
    public override string Permission => EnginePermissions.TakeOrders;

    /// <inheritdoc/>
    protected override Task<SyncState> HandleAsync(ReadSyncState query, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel) =>
        transaction.SyncState.ReadAsync(cancel);
}
