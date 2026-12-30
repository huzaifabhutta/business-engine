using Engine.Contracts.Queries;

namespace Modules.SelfOrdering.Spots;

/// <summary>Finds the spot that a code belongs to. Refused if the code is not exactly the one of now.</summary>
/// <param name="Code">What a phone scanned.</param>
public sealed record OpenSpot(string Code) : IQuery<Spot>;
