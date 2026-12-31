using Engine.Contracts.Security;
using Engine.Storage.Tests;
using Engine.Storage.Tests.Modules.Restaurant;
using Modules.Restaurant.Menu;

namespace Modules.Restaurant.Tests;

public sealed class MenuTests(PostgresServer server)
{
    [Theory]
    [OnEachDatabase]
    public async Task The_menu_shows_each_dish_with_its_sizes_and_the_extras_of_its_group(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        var menu = await diner.Site.AskAsync(new ReadMenu());

        Assert.Equal([diner.Main, diner.Bread], menu.Groups);
        Assert.Equal([diner.Karahi.ItemId, diner.Naan.ItemId], menu.Dishes.Select(d => d.ItemId).OrderBy(i => i == diner.Naan.ItemId));
        Assert.Equal([diner.Half, diner.Full], menu.Dishes.Single(d => d.ItemId == diner.Karahi.ItemId).Sizes);
        Assert.Equal([("Butter", 120m, diner.Main.GroupId), ("Very spicy", 0m, diner.Main.GroupId)], menu.Extras.Select(e => (e.Name, e.Price, e.GroupIds.Single())));
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_size_that_is_left_out_is_no_longer_sold_and_can_come_back(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        diner.Site.Role = StaffRole.Owner;
        await diner.Till.SendAsync(new SaveDish(diner.KarahiDish with { Sizes = [diner.Full with { Price = 1_900.50m }] }));
        Assert.Equal([diner.Full with { Price = 1_900.50m }], await SizesAsync(diner));

        await diner.Till.SendAsync(new SaveDish(diner.KarahiDish with { Sizes = [diner.Full, diner.Half] }));
        Assert.Equal([diner.Full, diner.Half], await SizesAsync(diner));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Wrong_menus_are_refused_and_only_the_owner_changes_prices(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        var dish = diner.KarahiDish;
        diner.Site.Role = StaffRole.Manager;
        Assert.Equal("permission.missing", await diner.Till.RefusalAsync(new SaveDish(dish)));
        Assert.Equal("permission.missing", await diner.Till.RefusalAsync(new SaveExtra(diner.Butter)));
        Assert.Equal("permission.missing", await diner.Till.RefusalAsync(new SaveMenuGroup(diner.Main)));

        diner.Site.Role = StaffRole.Owner;
        Assert.Equal("restaurant.size-missing", await diner.Till.RefusalAsync(new SaveDish(dish with { Sizes = [] })));
        Assert.Equal("restaurant.size-repeated", await diner.Till.RefusalAsync(new SaveDish(dish with { Sizes = [diner.Half, diner.Half with { Name = "Other" }] })));
        Assert.Equal("restaurant.name-used", await diner.Till.RefusalAsync(new SaveDish(dish with { Sizes = [diner.Half, diner.Full with { Name = "half" }] })));
        Assert.Equal("restaurant.name-invalid", await diner.Till.RefusalAsync(new SaveDish(dish with { Sizes = [diner.Half, diner.Full with { Name = null }] })));
        Assert.Equal("restaurant.price-invalid", await diner.Till.RefusalAsync(new SaveDish(dish with { Sizes = [diner.Half with { Price = -1 }] })));
        Assert.Equal("restaurant.price-invalid", await diner.Till.RefusalAsync(new SaveDish(dish with { Sizes = [diner.Half with { Price = 1.005m }] })));
        Assert.Equal("restaurant.group-unknown", await diner.Till.RefusalAsync(new SaveDish(dish with { GroupId = Guid.NewGuid() })));
        Assert.Equal("restaurant.size-of-other-dish", await diner.Till.RefusalAsync(new SaveDish(dish with { Sizes = [diner.Plain] })));
        Assert.Equal("restaurant.name-used", await diner.Till.RefusalAsync(new SaveExtra(diner.Butter with { ExtraId = Guid.NewGuid() })));
        Assert.Equal("restaurant.price-invalid", await diner.Till.RefusalAsync(new SaveExtra(diner.Butter with { Price = -5 })));
        Assert.Equal("restaurant.group-unknown", await diner.Till.RefusalAsync(new SaveExtra(diner.Butter with { GroupIds = [Guid.NewGuid()] })));
        Assert.Equal("restaurant.name-used", await diner.Till.RefusalAsync(new SaveMenuGroup(diner.Main with { GroupId = Guid.NewGuid() })));
        Assert.Equal([diner.Half, diner.Full], await SizesAsync(diner));
    }

    private static async Task<IReadOnlyList<DishSize>> SizesAsync(Diner diner) =>
        (await diner.Site.AskAsync(new ReadMenu())).Dishes.Single(d => d.ItemId == diner.Karahi.ItemId).Sizes;
}
