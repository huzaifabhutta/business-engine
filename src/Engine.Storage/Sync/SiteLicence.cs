using Engine.Core.Licences;

namespace Engine.Storage.Sync;

/// <summary>What support sees of the licence of a site.</summary>
/// <param name="Terms">What was agreed.</param>
/// <param name="IssuedAt">When it was last renewed, or null if never.</param>
/// <param name="ValidUntil">Until when the last one is valid.</param>
public sealed record SiteLicence(LicenceTerms Terms, DateTimeOffset? IssuedAt, DateTimeOffset? ValidUntil);
