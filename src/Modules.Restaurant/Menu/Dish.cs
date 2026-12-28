namespace Modules.Restaurant.Menu;

/// <summary>Where a dish is on the menu, and what it costs. Its name and tax category belong to the engine's item.</summary>
/// <param name="ItemId">The item.</param>
/// <param name="GroupId">The part of the menu.</param>
/// <param name="Position">Dishes are shown in this order.</param>
/// <param name="Sizes">At least one, in the order in which they are shown.</param>
public sealed record Dish(Guid ItemId, Guid GroupId, int Position, IReadOnlyList<DishSize> Sizes);
