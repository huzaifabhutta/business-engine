using Engine.Contracts.Queries;

namespace Modules.SelfOrdering.Spots;

/// <summary>Reads all spots of the site with their codes, to print them.</summary>
public sealed record ListSpots : IQuery<IReadOnlyList<SpotInfo>>;
