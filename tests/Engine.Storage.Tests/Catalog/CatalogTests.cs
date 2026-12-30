using Engine.Contracts.Catalog;
using Engine.Contracts.Commands;
using Engine.Contracts.Items;
using Engine.Contracts.Security;
using Engine.Runtime.Catalog;
using Engine.Runtime.Items;
using Engine.Storage.Tests.Modules.Restaurant;
using Engine.Storage.Tests.Sales;
using Modules.Restaurant.Menu;

namespace Engine.Storage.Tests.Catalog;

public sealed class CatalogTests(PostgresServer server)
{
    [Theory]
    [OnEachDatabase]
    public async Task Customers_see_the_menu_in_its_order_with_sizes_extras_and_prices(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        var menu = await ReadAsync(diner.Site);
        Assert.Equal([new(diner.Main.GroupId, "Main"), new(diner.Bread.GroupId, "Bread")], menu.Groups);
        Assert.Equal([(diner.Karahi.ItemId, "Chicken Karahi", diner.Main.GroupId), (diner.Naan.ItemId, "Naan", diner.Bread.GroupId)], menu.Entries.Select(e => (e.ItemId, e.Name, e.GroupId!.Value)));
        Assert.Equal([new(diner.Half.SizeId, "Half", 950), new(diner.Full.SizeId, "Full", 1_800)], menu.Entries[0].Variants);
        Assert.Equal([new(diner.Butter.ExtraId, "Butter", 120), new(diner.Spicy.ExtraId, "Very spicy", 0)], menu.Entries[0].Options);
        Assert.Equal([new CatalogVariant(diner.Plain.SizeId, null, 40)], menu.Entries[1].Variants);
        Assert.Empty(menu.Entries[1].Options);
    }

    [Theory]
    [OnEachDatabase]
    public async Task Customers_see_names_in_both_languages_and_the_colour_of_a_group(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        diner.Site.Role = StaffRole.Owner;
        await diner.Till.SendAsync(new SaveMenuGroup(diner.Main with { SecondName = " کڑاہی ", Color = GroupColor.Red }));
        await diner.Till.SendAsync(new SaveMenuGroup(diner.Bread with { SecondName = " " }));
        await diner.Till.SendAsync(new SaveItem(Named(diner.Karahi, " چکن کڑاہی ")));
        await diner.Till.SendAsync(new SaveItem(Named(diner.Naan, " ")));
        var menu = await ReadAsync(diner.Site);
        Assert.Equal([new(diner.Main.GroupId, "Main") { SecondName = "کڑاہی", Color = GroupColor.Red }, new(diner.Bread.GroupId, "Bread")], menu.Groups);
        Assert.Equal(["چکن کڑاہی", null], menu.Entries.Select(e => e.SecondName));
        Assert.Equal(diner.Karahi.ItemId, Assert.Single(await diner.Site.AskAsync(new FindItems("چکن"))).ItemId);
        Assert.Empty((await diner.Site.AskAsync(new ListItems())).Single(i => i.ItemId == diner.Naan.ItemId).Attributes);

        static Item Named(Item item, string name) => item with { Attributes = new Dictionary<string, string> { [ItemAttributes.SecondName] = name } };
    }

    [Theory]
    [OnEachDatabase]
    public async Task What_is_hidden_or_no_longer_sold_is_missing_and_so_is_a_group_without_anything(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        diner.Site.Role = StaffRole.Owner;
        await diner.Till.SendAsync(new SaveExtra(diner.Spicy with { IsActive = false }));
        await diner.Till.SendAsync(new SaveDish(diner.KarahiDish with { Sizes = [diner.Full] }));
        await diner.Till.SendAsync(new SaveDish(diner.NaanDish with { IsActive = false }));
        var menu = await ReadAsync(diner.Site);
        Assert.Equal("Main", Assert.Single(menu.Groups).Name);
        var karahi = Assert.Single(menu.Entries);
        Assert.Equal(("Full", "Butter"), (Assert.Single(karahi.Variants).Name, Assert.Single(karahi.Options).Name));

        await diner.Till.SendAsync(new SaveDish(diner.NaanDish));
        await diner.Till.SendAsync(new SaveMenuGroup(diner.Main with { IsActive = false }));
        Assert.Equal("Naan", Assert.Single((await ReadAsync(diner.Site)).Entries).Name);

        await diner.Till.SendAsync(new SaveItem(diner.Naan with { IsActive = false }));
        menu = await ReadAsync(diner.Site);
        Assert.Empty(menu.Entries);
        Assert.Empty(menu.Groups);
    }

    [Theory]
    [OnEachDatabase]
    public async Task What_is_sold_out_stays_visible_and_is_marked_for_one_size_or_all(DatabaseKind kind)
    {
        await using var diner = await Diner.OpenAsync(kind, server);
        await diner.Till.SendAsync(new ChangeAvailability(diner.Karahi.ItemId, diner.Full.SizeId, Availability.SoldOut));
        await diner.Till.SendAsync(new ChangeAvailability(diner.Naan.ItemId, null, Availability.SoldOut));
        var menu = await ReadAsync(diner.Site);
        Assert.Equal([false, true, true], menu.Entries.SelectMany(e => e.Variants).Select(v => v.IsSoldOut));

        await diner.Till.SendAsync(new ChangeAvailability(diner.Naan.ItemId, null, Availability.Available));
        Assert.Equal([false, true, false], (await ReadAsync(diner.Site)).Entries.SelectMany(e => e.Variants).Select(v => v.IsSoldOut));
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_business_without_a_menu_offers_its_items_as_they_are(DatabaseKind kind)
    {
        await using var till = await Till.OpenAsync(kind, server);
        await till.Site.SendAsync(new SaveItem(till.Small with { IsActive = false }));
        await till.SendAsync(new ChangeAvailability(till.Large.ItemId, null, Availability.SoldOut));
        var content = await ReadAsync(till.Site);
        Assert.Empty(content.Groups);
        Assert.DoesNotContain(content.Entries, e => e.ItemId == till.Small.ItemId);
        var entry = content.Entries.Single(e => e.ItemId == till.Large.ItemId);
        Assert.Equal((till.Large.Name, null), (entry.Name, entry.GroupId));
        Assert.Equal(new CatalogVariant(null, null, till.Large.Price.Amount) { IsSoldOut = true }, Assert.Single(entry.Variants));
        Assert.Empty(entry.Options);
    }

    [Fact]
    public async Task A_site_that_does_not_exist_offers_nothing_and_says_so()
    {
        await using var till = await Till.OpenAsync(DatabaseKind.Postgres, server);
        var reader = new CatalogReader(till.Site.Database, till.Site.Time, till.Site.Modules);
        var refusal = await Assert.ThrowsAsync<CommandRefusedException>(() => reader.ReadAsync(till.Site.Business, Guid.NewGuid(), TestContext.Current.CancellationToken));
        Assert.Equal("settings.missing", refusal.Code);
    }

    private static Task<CatalogContent> ReadAsync(TestSite site) =>
        new CatalogReader(site.Database, site.Time, site.Modules).ReadAsync(site.Business, site.Site, TestContext.Current.CancellationToken);
}
