namespace Engine.Contracts.Catalog;

/// <summary>Something that a customer can add to an item.</summary>
/// <param name="OptionId">Its ID.</param>
/// <param name="Name">Its name.</param>
/// <param name="Price">What it adds to the price, in rupees. Can be zero.</param>
public sealed record CatalogOption(Guid OptionId, string Name, decimal Price);
