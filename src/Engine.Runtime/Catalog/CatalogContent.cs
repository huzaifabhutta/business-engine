using Engine.Contracts.Catalog;

namespace Engine.Runtime.Catalog;

/// <summary>What a site offers to customers.</summary>
/// <param name="Groups">Those with something in them.</param>
/// <param name="Entries">In the order in which they are shown.</param>
public sealed record CatalogContent(IReadOnlyList<CatalogGroup> Groups, IReadOnlyList<CatalogEntry> Entries);
