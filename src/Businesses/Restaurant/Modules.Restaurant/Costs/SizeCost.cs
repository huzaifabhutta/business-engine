namespace Modules.Restaurant.Costs;

/// <summary>What one size of a dish costs the restaurant.</summary>
/// <param name="SizeId">The size.</param>
/// <param name="Cost">Roughly, in rupees, for everything that goes into it. Null if nobody knows.</param>
public sealed record SizeCost(Guid SizeId, decimal? Cost);
