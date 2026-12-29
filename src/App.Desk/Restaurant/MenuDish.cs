using Engine.Contracts.Items;
using Modules.Restaurant.Menu;

namespace App.Desk.Restaurant;

/// <summary>A dish with what the engine knows about the item behind it.</summary>
internal sealed record MenuDish(Dish Dish, ItemInfo Item)
{
    public Guid GroupId => Dish.GroupId;

    public string Name => Item.Name;

    public IReadOnlyList<DishSize> Sizes => Dish.Sizes;
}
