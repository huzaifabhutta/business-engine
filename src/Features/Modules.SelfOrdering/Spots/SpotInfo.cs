namespace Modules.SelfOrdering.Spots;

/// <summary>A spot with what is printed for it.</summary>
/// <param name="Spot">The spot.</param>
/// <param name="Code">What the address in the QR code ends with.</param>
public sealed record SpotInfo(Spot Spot, string Code);
