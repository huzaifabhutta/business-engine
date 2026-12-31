using Engine.Contracts.Items;

namespace Modules.Restaurant.Menu.Rows;

/// <summary>A dish that an import adds or changes.</summary>
/// <param name="Item">The item from now on.</param>
/// <param name="ItemBefore">The item until now, or null.</param>
/// <param name="Dish">Its place, sizes and prices from now on.</param>
/// <param name="DishBefore">The same until now, or null.</param>
internal sealed record PlannedDish(ItemInfo Item, ItemInfo? ItemBefore, Dish Dish, Dish? DishBefore)
{
    public bool IsNew => DishBefore is null;

    public bool IsItemChanged => ItemBefore is null
        || Item with { Attributes = ItemBefore.Attributes } != ItemBefore
        || SecondNameOf(Item) != SecondNameOf(ItemBefore);

    public bool IsChanged => IsItemChanged || DishBefore is null || Dish with { Sizes = DishBefore.Sizes } != DishBefore || !Dish.Sizes.SequenceEqual(DishBefore.Sizes);

    public static string? SecondNameOf(ItemInfo item) => item.Attributes.GetValueOrDefault(ItemAttributes.SecondName);
}
