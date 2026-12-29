namespace Engine.Contracts.Catalog;

/// <summary>What a customer chose. The engine makes the line of the order from it, so a phone never decides about names, prices or tax.</summary>
/// <param name="ItemId">The item.</param>
/// <param name="VariantId">The version of it, or null if there are none.</param>
/// <param name="OptionIds">What to add.</param>
/// <param name="Quantity">How many.</param>
/// <param name="Note">A wish, or null.</param>
/// <param name="Price">What the customer saw as the price for one, with options. Another price now is a reason to refuse.</param>
public sealed record CatalogChoice(Guid ItemId, Guid? VariantId, IReadOnlyList<Guid> OptionIds, decimal Quantity, string? Note, decimal Price);
