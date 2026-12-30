namespace Modules.Restaurant.Menu;

/// <summary>What one dish can cost now.</summary>
/// <param name="IsShown">False when it or its part of the menu is hidden.</param>
/// <param name="Sizes">The price of each size.</param>
/// <param name="Extras">What each extra adds.</param>
internal sealed record DishPrices(bool IsShown, IReadOnlyDictionary<Guid, decimal> Sizes, IReadOnlyDictionary<Guid, decimal> Extras);
