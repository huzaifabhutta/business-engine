namespace Modules.Restaurant.Menu;

/// <summary>A size in which a dish is sold. The engine knows it as a variant.</summary>
/// <param name="SizeId">Its ID, which orders and sales use as the variant.</param>
/// <param name="Name">For example "Half". Null if the dish has only one size.</param>
/// <param name="Price">The price in rupees, without extras.</param>
public sealed record DishSize(Guid SizeId, string? Name, decimal Price);
