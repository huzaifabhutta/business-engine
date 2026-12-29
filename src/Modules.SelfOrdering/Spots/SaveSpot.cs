using Engine.Contracts.Commands;

namespace Modules.SelfOrdering.Spots;

/// <summary>Adds or changes a spot. Its code stays the same. Returns the code.</summary>
/// <param name="Spot">The spot.</param>
public sealed record SaveSpot(Spot Spot) : ICommand<string>;
