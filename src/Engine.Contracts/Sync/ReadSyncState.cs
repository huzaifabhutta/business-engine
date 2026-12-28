using Engine.Contracts.Queries;

namespace Engine.Contracts.Sync;

/// <summary>Whether the copy in the cloud is up to date. Everyone who works at the site may see it.</summary>
public sealed record ReadSyncState : IQuery<SyncState>;
