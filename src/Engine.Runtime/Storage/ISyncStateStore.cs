using Engine.Contracts.Sync;

namespace Engine.Runtime.Storage;

/// <summary>What is known about sending to the cloud.</summary>
public interface ISyncStateStore
{
    /// <summary>Reads how it goes.</summary>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The state, also if the site does not send.</returns>
    Task<SyncState> ReadAsync(CancellationToken cancel);
}
