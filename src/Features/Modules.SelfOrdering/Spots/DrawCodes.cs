using Engine.Contracts.Queries;

namespace Modules.SelfOrdering.Spots;

/// <summary>Draws the codes of all spots that are in use, or of one, to print them.</summary>
/// <param name="Address">The page for guests, on the internet. The code follows after a #.</param>
/// <param name="SpotId">Only this one, or null for all.</param>
public sealed record DrawCodes(string Address, Guid? SpotId) : IQuery<IReadOnlyList<DrawnCode>>;
