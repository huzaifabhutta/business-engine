namespace Modules.SelfOrdering.Spots;

/// <summary>A spot with the key that signs its code.</summary>
/// <param name="Spot">The spot.</param>
/// <param name="Key">Known to nobody but the programs of the business.</param>
internal sealed record SpotKey(Spot Spot, byte[] Key);
