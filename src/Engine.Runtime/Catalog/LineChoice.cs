using Engine.Contracts.Catalog;

namespace Engine.Runtime.Catalog;

/// <summary>What was chosen for one line of a sale.</summary>
/// <param name="LineId">The ID that the line gets.</param>
/// <param name="Choice">What was chosen.</param>
public sealed record LineChoice(Guid LineId, CatalogChoice Choice);
