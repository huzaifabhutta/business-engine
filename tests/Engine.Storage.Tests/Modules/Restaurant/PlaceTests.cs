using Engine.Contracts.Security;
using Modules.Restaurant.Kitchen;

namespace Engine.Storage.Tests.Modules.Restaurant;

public sealed class PlaceTests(PostgresServer server)
{
    [Theory]
    [OnEachDatabase]
    public async Task Each_part_of_the_menu_is_made_in_one_place_and_can_go_to_another(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        var (kitchen, tandoor) = await diner.OpenKitchensAsync();
        Assert.Equivalent(new[] { kitchen, tandoor }, await diner.Site.AskAsync(new ListPlaces()), strict: true);

        diner.Site.Role = StaffRole.Manager;
        await diner.Till.SendAsync(new SavePlace(kitchen with { Name = " Main kitchen ", GroupIds = [diner.Main.GroupId, diner.Bread.GroupId] }));
        var places = await diner.Site.AskAsync(new ListPlaces());
        Assert.Equal(["Main kitchen", "Tandoor"], places.Select(p => p.Name));
        Assert.Equal([2, 0], places.Select(p => p.GroupIds.Count));

        // Now nothing is made at the tandoor, so it can close.
        await diner.Till.SendAsync(new SavePlace(tandoor with { GroupIds = [], IsActive = false }));
        Assert.Equal([true, false], (await diner.Site.AskAsync(new ListPlaces())).Select(p => p.IsActive));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Places_where_nobody_would_see_an_order_are_refused(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        var (kitchen, tandoor) = await diner.OpenKitchensAsync();
        Assert.Equal("permission.missing", await diner.Till.RefusalAsync(new SavePlace(kitchen)));

        diner.Site.Role = StaffRole.Manager;
        Assert.Equal("restaurant.place-silent", await diner.Till.RefusalAsync(new SavePlace(kitchen with { HasScreen = false, HasPrinter = false })));
        Assert.Equal("restaurant.place-in-use", await diner.Till.RefusalAsync(new SavePlace(kitchen with { IsActive = false })));
        Assert.Equal("restaurant.group-unknown", await diner.Till.RefusalAsync(new SavePlace(kitchen with { GroupIds = [Guid.NewGuid()] })));
        Assert.Equal("restaurant.name-used", await diner.Till.RefusalAsync(new SavePlace(tandoor with { Name = "KITCHEN" })));
        Assert.Equal("restaurant.name-invalid", await diner.Till.RefusalAsync(new SavePlace(tandoor with { Name = " " })));
        Assert.Equivalent(new[] { kitchen, tandoor }, await diner.Site.AskAsync(new ListPlaces()), strict: true);
    }
}
