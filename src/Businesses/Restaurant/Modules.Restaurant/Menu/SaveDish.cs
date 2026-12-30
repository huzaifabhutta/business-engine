using Engine.Contracts.Commands;

namespace Modules.Restaurant.Menu;

/// <summary>
/// Puts an item on the menu, or changes its place, sizes and prices. Returns the ID of the item. The item itself is saved with
/// the engine's own command, with the lowest price of all sizes, because the engine treats a lower price as a discount.
/// </summary>
/// <param name="Dish">The dish with all its sizes. A size that is left out is no longer sold.</param>
public sealed record SaveDish(Dish Dish) : ICommand<Guid>;
