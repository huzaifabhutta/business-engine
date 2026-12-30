using App.Desk.Parts;
using Engine.Contracts.Catalog;
using Engine.Contracts.Items;
using Engine.Runtime.Items;
using Engine.Storage.Tests;
using Modules.Restaurant.Menu;

namespace App.Desk.Tests;

public sealed class SecondNameTests
{
    [Fact]
    public async Task Dishes_have_both_names_and_the_colour_of_their_part_of_the_menu_and_are_found_by_either_name()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        var drinks = (await node.Counter.AskAsync(new ReadMenu())).Groups.Single(g => g.Name == "Drinks");
        await node.Counter.SendAsync(new SaveMenuGroup(drinks with { SecondName = "مشروبات", Color = GroupColor.Teal }));
        var item = Sample.Item("LASSI", "Sweet Lassi", 200) with { Attributes = new Dictionary<string, string> { [ItemAttributes.SecondName] = "میٹھی لسی" } };
        await node.Counter.SendAsync(new SaveItem(item));
        await node.Counter.SendAsync(new SaveDish(new Dish(item.ItemId, drinks.GroupId, 9, true, [new DishSize(Guid.NewGuid(), null, 200)])));

        await using var cashier = await Cashier.SignInAsync(node, "Sana");
        await cashier.OpenTableAsync("4");
        await cashier.SeesAsync("Drinks · مشروبات");
        await cashier.TypeAsync("لسی");
        await cashier.SeesAsync("* Sweet Lassi · میٹھی لسی · LASSI · Rs 200");
        Assert.Equal(GroupColor.Teal, await cashier.LookAsync(d => d.Screen.Parts.OfType<ListPart>().Single(p => p.Label == "Menu").Chosen!.Color));
        await cashier.PressAsync(DeskKey.Enter);
        Assert.Equal(["1 · Sweet Lassi · Rs 200 · New"], await cashier.RowsAsync("Order"));
    }
}
