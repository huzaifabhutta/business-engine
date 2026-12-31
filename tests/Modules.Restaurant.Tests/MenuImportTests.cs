using System.Globalization;
using Engine.Contracts.Activity;
using Engine.Contracts.Items;
using Engine.Contracts.Security;
using Engine.Runtime.Catalog;
using Engine.Storage.Tests;
using Engine.Storage.Tests.Modules.Restaurant;
using Engine.Storage.Tests.Sales;
using Modules.Restaurant.Menu;
using Modules.Restaurant.Menu.Rows;

namespace Modules.Restaurant.Tests;

/// <summary>A menu that comes from a file, all of it or nothing.</summary>
public sealed class MenuImportTests(PostgresServer server)
{
    private static readonly DateOnly Today = new(2026, 12, 28);

    [Theory]
    [OnEachDatabase]
    public async Task Three_hundred_rows_become_a_menu_at_once(DatabaseKind kind)
    {
        await using var diner = await OpenAsync(kind);
        MenuRow[] rows =
        [
            .. Enumerable.Range(0, 300).Select(i => new MenuRow(i + 2)
            {
                Category = $"Category {i / 30}", CategorySecondName = "زمرہ", Name = $"Dish {i / 2}", Size = i % 2 == 0 ? "Half" : "Full", Price = (100 + i).ToString(CultureInfo.InvariantCulture),
            }),
        ];
        Assert.Equal((0, 150, 0, 0, 10), Counts(await diner.Site.AskAsync(new CheckMenuRows(rows))));
        Assert.Equal(2, (await diner.Site.AskAsync(new ReadMenu())).Dishes.Count);
        Assert.Equal((0, 150, 0, 0, 10), Counts(await diner.Till.SendAsync(new ImportMenu(rows))));

        // The site had two dishes, and two items that are on no menu.
        var (menu, items) = await ReadAsync(diner);
        Assert.Equal((152, 12, 154), (menu.Dishes.Count, menu.Groups.Count, items.Count));
        var last = items.Values.Single(i => i.Name == "Dish 149");
        Assert.Equal((398m, "standard", "piece"), (last.Price, last.TaxCategory, last.Unit));
        Assert.Equal([("Half", 398m), ("Full", 399m)], menu.Dishes.Single(d => d.ItemId == last.ItemId).Sizes.Select(s => (s.Name, s.Price)));
        Assert.Equal(154, items.Values.Select(i => i.Code).Distinct().Count());

        // People tell the parts of the menu apart by their colour.
        Assert.Equal(6, menu.Groups.Where(g => g.Name.StartsWith("Category", StringComparison.Ordinal)).Select(g => g.Color).Distinct().Count());

        // The same file once more changes nothing.
        Assert.Equal((0, 0, 0, 150, 0), Counts(await diner.Till.SendAsync(new ImportMenu(rows))));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Each_wrong_cell_is_named_and_nothing_is_saved_while_there_is_one(DatabaseKind kind)
    {
        await using var diner = await OpenAsync(kind);
        MenuRow[] rows =
        [
            new(2) { Category = "Rice", Name = "Biryani", Price = "450" },
            new(3) { Category = "Rice", Price = "450" },
            new(4) { Name = "Pulao", Price = "450" },
            new(5) { Category = "Rice", Name = "Zarda", Price = "Rs four" },
            new(6) { Category = "Rice", Name = "Kheer" },
            new(7) { Category = "Rice", Name = "Plain rice", Price = "10.005" },
            new(8) { Category = "Rice", Name = new string('a', 61), Price = "-5" },
            new(9) { Category = "Rice", Name = "Sweet rice", Price = "100", TaxCategory = "Luxury", IncludesTax = "perhaps" },
            new(10) { Category = "Rice", Code = "T", Name = "Tea", Size = "Cup", Price = "100", IsActive = "Yes" },
            new(11) { Category = "Drinks", Code = "T", Name = "Coffee", Size = "cup", Price = "100", IsActive = "نہیں" },
            new(12) { Category = "Rice", Code = "T", Price = "100" },
            new(13) { Code = "K", Name = "Chicken Karahi", Price = "1000" },
            new(14) { Name = "chicken karahi", Size = "Full", Price = "2000" },
        ];
        var check = await diner.Site.AskAsync(new CheckMenuRows(rows));
        Assert.Equal(
            [
                new(3, MenuColumn.Name, MenuProblemKind.Missing, null),
                new(4, MenuColumn.Category, MenuProblemKind.Missing, null),
                new(5, MenuColumn.Price, MenuProblemKind.NotPrice, null),
                new(6, MenuColumn.Price, MenuProblemKind.Missing, null),
                new(7, MenuColumn.Price, MenuProblemKind.NotPrice, null),
                new(8, MenuColumn.Name, MenuProblemKind.TooLong, null),
                new(8, MenuColumn.Price, MenuProblemKind.NotPrice, null),
                new(9, MenuColumn.TaxCategory, MenuProblemKind.Unknown, null),
                new(9, MenuColumn.IncludesTax, MenuProblemKind.NotYesOrNo, null),
                new(11, MenuColumn.Category, MenuProblemKind.Differs, 10),
                new(11, MenuColumn.Name, MenuProblemKind.Differs, 10),
                new(11, MenuColumn.Size, MenuProblemKind.Repeated, 10),
                new(11, MenuColumn.IsActive, MenuProblemKind.Differs, 10),
                new(12, MenuColumn.Size, MenuProblemKind.Missing, null),
                new(13, MenuColumn.Size, MenuProblemKind.Missing, null),
                new(14, MenuColumn.Name, MenuProblemKind.Repeated, 13),
            ],
            check.Problems);
        var before = await ReadAsync(diner);
        Assert.Equal("restaurant.import-wrong", await diner.Till.RefusalAsync(new ImportMenu(rows)));
        var after = await ReadAsync(diner);
        Assert.Equal(before.Items.Keys, after.Items.Keys);
        Assert.Equal(before.Menu.Groups, after.Menu.Groups);
        Assert.Equal("restaurant.import-empty", await diner.Till.RefusalAsync(new ImportMenu([])));
        Assert.Equal("restaurant.import-too-long", await diner.Till.RefusalAsync(new ImportMenu([.. Enumerable.Range(2, 2_001).Select(i => new MenuRow(i))])));
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_file_changes_only_what_it_says_and_removes_nothing(DatabaseKind kind)
    {
        await using var diner = await OpenAsync(kind);
        var check = await diner.Till.SendAsync(new ImportMenu(
        [
            new(2) { Code = "K", Size = "full", Price = "1,950.50" },
            new(3) { Code = "K", Size = "Family", Price = "3500" },
            new(4) { Name = "naan", Category = "BREAD", CategorySecondName = "روٹی", SecondName = "نان", IncludesTax = "yes" },
        ]));
        Assert.Equal((0, 0, 2, 0, 0), Counts(check));
        var (menu, items) = await ReadAsync(diner);
        var karahi = menu.Dishes.Single(d => d.ItemId == diner.Karahi.ItemId);
        Assert.Equal([diner.Half, diner.Full with { Price = 1_950.50m }], karahi.Sizes.Take(2));
        Assert.Equal(("Family", 3_500m, diner.Main.GroupId), (karahi.Sizes[2].Name, karahi.Sizes[2].Price, karahi.GroupId));
        Assert.Equal((950m, "Chicken Karahi", "K"), (items[karahi.ItemId].Price, items[karahi.ItemId].Name, items[karahi.ItemId].Code));

        // Found by its name, whose letters stay as they were.
        var naan = items[diner.Naan.ItemId];
        Assert.Equal(("Naan", "نان", true, 40m), (naan.Name, naan.Attributes[ItemAttributes.SecondName], naan.IncludesTax, naan.Price));
        Assert.Equal([diner.Main, diner.Bread with { SecondName = "روٹی" }], menu.Groups);

        // Sizes with names take the place of the one without.
        await diner.Till.SendAsync(new ImportMenu([new(2) { Name = "Naan", Size = "Small", Price = "30" }, new(3) { Name = "Naan", Size = "Large", Price = "60" }]));
        (menu, items) = await ReadAsync(diner);
        Assert.Equal([("Small", 30m), ("Large", 60m)], menu.Dishes.Single(d => d.ItemId == naan.ItemId).Sizes.Select(s => (s.Name, s.Price)));
        Assert.Equal(30, items[naan.ItemId].Price);

        // With a code, a dish can also get another name, be hidden or move.
        await diner.Till.SendAsync(new ImportMenu([new(2) { Code = "N", Name = "Tandoori Naan", Category = "Main", IsActive = "No", Size = "Small" }]));
        (menu, items) = await ReadAsync(diner);
        Assert.Equal(("Tandoori Naan", diner.Main.GroupId, false), (items[naan.ItemId].Name, menu.Dishes.Single(d => d.ItemId == naan.ItemId).GroupId, menu.Dishes.Single(d => d.ItemId == naan.ItemId).IsActive));
    }

    [Theory]
    [OnEachDatabase]
    public async Task The_log_has_one_entry_with_each_price_that_changed(DatabaseKind kind)
    {
        await using var diner = await OpenAsync(kind);
        await diner.Till.SendAsync(new ImportMenu([new(2) { Code = "K", Size = "Full", Price = "2000" }, new(3) { Category = "Main", Name = "Daal", Price = "300" }]));
        var entry = Assert.Single((await diner.Site.AskAsync(new SearchActivity(Today, Today) { Actions = ["restaurant.import-menu"] })).Entries);
        Assert.Equal([new("price", "Chicken Karahi, Full", "1800", "2000"), new("added", null, null, "1")], entry.Facts.Select(f => f with { Before = Whole(f.Before), Now = Whole(f.Now) }));

        static string? Whole(string? amount) => amount?.Split('.')[0];
    }

    [Theory]
    [OnEachDatabase]
    public async Task Only_whoever_manages_items_imports_a_menu(DatabaseKind kind)
    {
        await using var diner = await OpenAsync(kind);
        diner.Site.Role = StaffRole.Manager;
        Assert.Equal("permission.missing", await diner.Till.RefusalAsync(new ImportMenu([new(2) { Code = "K", Size = "Full", Price = "1" }])));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Each_starting_menu_fills_an_empty_restaurant(DatabaseKind kind)
    {
        await using var diner = await OpenAsync(kind);
        var menus = await diner.Site.AskAsync(new ListStartingMenus());
        Assert.Equal(["karahi", "fast-food", "cafe"], menus.Select(m => m.Name));
        Assert.All(menus.SelectMany(m => m.Rows), row => Assert.All([row.SecondName, row.CategorySecondName], name => Assert.Matches(@"[\u0600-\u06FF]", name)));
        foreach (var menu in menus)
        {
            await using var site = await TestSite.CreateAsync(kind, server, [new RestaurantModule()]);
            var till = await Till.OpenAsync(site, [RestaurantModule.ModuleName]);
            site.Role = StaffRole.Owner;
            var check = await till.SendAsync(new ImportMenu(menu.Rows));
            Assert.Empty(check.Problems);
            Assert.InRange(check.Added, 20, 40);
            Assert.All((await site.AskAsync(new ReadMenu())).Dishes, d => Assert.All(d.Sizes, s => Assert.True(s.Price > 0)));
            Assert.Equal(check.AddedGroups, (await site.AskAsync(new ReadCatalog())).Groups.Count);
        }
    }

    private async Task<Diner> OpenAsync(DatabaseKind kind)
    {
        var diner = await Diner.OpenAsync(kind, server);
        diner.Site.Role = StaffRole.Owner;
        return diner;
    }

    private static (int Problems, int Added, int Changed, int Unchanged, int Groups) Counts(MenuCheck check) =>
        (check.Problems.Count, check.Added, check.Changed, check.Unchanged, check.AddedGroups);

    private static async Task<(MenuContent Menu, Dictionary<Guid, ItemInfo> Items)> ReadAsync(Diner diner) =>
        (await diner.Site.AskAsync(new ReadMenu()), (await diner.Site.AskAsync(new ListItems())).ToDictionary(i => i.ItemId));
}
