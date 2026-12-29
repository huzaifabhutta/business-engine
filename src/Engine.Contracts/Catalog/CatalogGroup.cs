namespace Engine.Contracts.Catalog;

/// <summary>Things that are shown together.</summary>
/// <param name="GroupId">Its ID.</param>
/// <param name="Name">Its name.</param>
public sealed record CatalogGroup(Guid GroupId, string Name);
