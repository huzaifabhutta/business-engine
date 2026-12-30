using Engine.Contracts.Items;
using Modules.Restaurant.Menu;

namespace Screens.Restaurant;

/// <summary>A dish with what the engine knows about the item behind it.</summary>
internal sealed record MenuDish(Dish Dish, ItemInfo Item)
{
    public Guid GroupId => Dish.GroupId;

    public string Name => Item.Name;

    public string? SecondName => Item.Attributes.GetValueOrDefault(ItemAttributes.SecondName);

    public IReadOnlyList<DishSize> Sizes => Dish.Sizes;
}
