using App.Site.Tests;
using Engine.Runtime.Items;
using Engine.Storage.Tests;
using Modules.Restaurant.Menu;
using Modules.Restaurant.Tables;

namespace App.Screens.Tests;

/// <summary>Twelve tables and six dishes.</summary>
internal static class SmallRestaurant
{
    public static async Task FillAsync(Screen counter)
    {
        var (hall, roof) = (new Area(Guid.NewGuid(), "Hall", 1, true), new Area(Guid.NewGuid(), "Roof", 2, true));
        await counter.SendAsync(new SaveArea(hall));
        await counter.SendAsync(new SaveArea(roof));
        for (var i = 1; i <= 12; i++)
            await counter.SendAsync(new SaveTable(new Table(Guid.NewGuid(), i <= 8 ? hall.AreaId : roof.AreaId, $"{i}", i % 3 == 0 ? 8 : 4, true)));

        var main = await AddGroupAsync(counter, "Karahi & Handi", 1);
        var bread = await AddGroupAsync(counter, "Tandoor", 2);
        var drinks = await AddGroupAsync(counter, "Drinks", 3);
        await AddDishAsync(counter, main, 1, "Chicken Karahi", ("Half", 950), ("Full", 1_800));
        await AddDishAsync(counter, main, 2, "Mutton Karahi", ("Half", 1_750), ("Full", 3_400));
        await AddDishAsync(counter, main, 3, "Paneer Handi", ("Half", 890), ("Full", 1_650));
        await AddDishAsync(counter, bread, 1, "Naan", (null, 40));
        await AddDishAsync(counter, bread, 2, "Roghni Naan", (null, 90));
        await AddDishAsync(counter, drinks, 1, "Mint Margarita", (null, 280));
        await counter.SendAsync(new SaveExtra(new Extra(Guid.NewGuid(), "Butter", 120, true, [main])));
        await counter.SendAsync(new SaveExtra(new Extra(Guid.NewGuid(), "Boneless", 250.50m, true, [main])));
    }

    public static Task<Guid> AddGroupAsync(Screen counter, string name, int position) => counter.SendAsync(new SaveMenuGroup(new MenuGroup(Guid.NewGuid(), name, position, true)));

    public static async Task AddDishAsync(Screen counter, Guid group, int position, string name, params (string? Name, decimal Price)[] sizes)
    {
        // A few characters of an ID are the same for two groups now and then.
        var item = Sample.Item($"{group:N}"[^12..] + position, name, sizes.Min(s => s.Price));
        await counter.SendAsync(new SaveItem(item));
        await counter.SendAsync(new SaveDish(new Dish(item.ItemId, group, position, true, [.. sizes.Select(s => new DishSize(Guid.NewGuid(), s.Name, s.Price))])));
    }
}
