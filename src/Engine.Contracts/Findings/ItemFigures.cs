namespace Engine.Contracts.Findings;

/// <summary>What was sold of one item and variant.</summary>
/// <param name="ItemId">The item.</param>
/// <param name="VariantId">The version of the item, if any.</param>
/// <param name="Name">Its name on the bills, without options that a customer added.</param>
/// <param name="Bills">On how many bills it is. One large order is still one bill.</param>
/// <param name="Quantity">Sold minus returned.</param>
/// <param name="Net">Before tax.</param>
public sealed record ItemFigures(Guid ItemId, Guid? VariantId, string Name, int Bills, decimal Quantity, decimal Net);
