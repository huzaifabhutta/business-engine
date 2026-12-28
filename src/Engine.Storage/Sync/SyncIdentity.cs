using Engine.Contracts.Security;

namespace Engine.Storage.Sync;

/// <summary>Who sends to the cloud.</summary>
/// <param name="BusinessId">The business.</param>
/// <param name="SiteId">The site.</param>
/// <param name="NodeId">The computer. The cloud accepts one for each site.</param>
/// <param name="Key">Proves that it is this site.</param>
public sealed record SyncIdentity(Guid BusinessId, Guid SiteId, Guid NodeId, SecretText Key);
