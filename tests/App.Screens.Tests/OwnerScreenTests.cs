using System.Text.Json;
using System.Text.Json.Nodes;
using Engine.Contracts.Items;
using Engine.Contracts.Orders;
using Engine.Core.Amounts;
using Engine.Core.Billing;
using Engine.Runtime.Items;
using Engine.Runtime.Settings;
using Engine.Storage.Sql;
using Microsoft.Data.Sqlite;
using Microsoft.Playwright;

namespace App.Screens.Tests;

[Trait("Speed", "Slow")]
public sealed class OwnerScreenTests(Browser browser)
{
    [Fact]
    public async Task Staff_see_when_the_online_copy_was_last_up_to_date()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var tablet = await node.AddAsync("Sana", RestaurantNode.StaffPin, 820, 1180);
        var copy = tablet.Page.Locator("header .copy");
        await Assertions.Expect(copy).ToBeHiddenAsync();

        var now = DateTimeOffset.UtcNow;
        await SetAsync("INSERT INTO sync_state (business_id, site_id, confirmed_number, last_success_at, compared_at, difference_count) "
            + $"SELECT business_id, site_id, 0, '{SqlText.From(now)}', '{SqlText.From(now)}', 0 FROM site_settings LIMIT 1");
        await tablet.Page.ReloadAsync();
        await Assertions.Expect(copy).ToContainTextAsync($"{now.ToLocalTime():HH:mm}");
        await Assertions.Expect(copy).ToHaveClassAsync("quiet copy good");
        await tablet.PictureAsync("copy-1-good");

        // Three days later there is still no internet, and two records differ.
        await SetAsync($"UPDATE sync_state SET last_success_at = '{SqlText.From(now.AddDays(-3))}', problem = 'sync.no-connection', difference_count = 2");
        await tablet.Page.ReloadAsync();
        await Assertions.Expect(copy).ToContainTextAsync($"{now.AddDays(-3).ToLocalTime():dd-MM-yyyy}");
        await Assertions.Expect(copy).ToHaveClassAsync("quiet copy late");
        await copy.ClickAsync();
        await tablet.SeesAsync($"{now.AddDays(-3).ToLocalTime():dd-MM-yyyy HH:mm}");
        await tablet.SeesAsync("No internet connection.");
        await tablet.SeesAsync("The verification found 2 differences.");
        await tablet.PictureAsync("copy-2-late");

        async Task SetAsync(string sql)
        {
            await using var connection = new SqliteConnection($"Data Source={Path.Combine(node.Node.Folder, "site.db")};Pooling=False");
            await connection.OpenAsync(TestContext.Current.CancellationToken);
            await using var command = connection.CreateCommand();
            command.CommandText = sql;
            Assert.Equal(1, await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken));
        }
    }

    [Fact]
    public async Task A_price_from_the_internet_appears_by_itself_and_owners_read_why_they_cannot_change_it_here()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var owner = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin);
        await owner.GoToAsync("Menu");
        await owner.SeesAsync("Mint Margarita");

        await using var connection = new SqliteConnection($"Data Source={Path.Combine(node.Node.Folder, "site.db")};Pooling=False");
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = "INSERT INTO sync_state (business_id, site_id, confirmed_number, difference_count) SELECT business_id, site_id, 0, 0 FROM site_settings LIMIT 1";
            await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
        }

        var item = await ChangeAsync("items", "name = 'Mint Margarita'", "name", "Special Margarita");
        var size = await ChangeAsync("restaurant_sizes", "item_id = (SELECT item_id FROM items WHERE name = 'Mint Margarita')", "price_paisa", 31_500);
        await node.Node.SendInsideAsync(new ReceiveSettings(new SettingsDownload(5, false, [item, size])));
        await owner.SeesAsync("Special Margarita");
        await owner.SeesAsync("Rs 315");

        await owner.PressAsync("Special Margarita");
        await owner.PressAsync("Save");
        await owner.SeesAsync("This setting is managed online.");
        await owner.PictureAsync("settings-managed-online");

        async Task<SettingsRow> ChangeAsync(string table, string condition, string column, JsonNode value)
        {
            await using var command = connection.CreateCommand();
            command.CommandText = $"SELECT * FROM {table} WHERE {condition}";
            await using var row = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
            Assert.True(await row.ReadAsync(TestContext.Current.CancellationToken));
            var json = JsonSerializer.SerializeToNode(Enumerable.Range(0, row.FieldCount).ToDictionary(row.GetName, i => row.IsDBNull(i) ? null : row.GetValue(i)))!;
            json[column] = value;
            return new SettingsRow(table, false, json.ToJsonString());
        }
    }

    [Fact]
    public async Task An_owner_starts_with_nothing_and_makes_tables_and_a_menu_that_can_be_ordered()
    {
        await using var node = await RestaurantNode.OpenAsync(browser, isFilled: false);
        var owner = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin);
        await owner.GoToAsync("Tables");
        await owner.SeesAsync("No tables yet.");
        await owner.GoToAsync("Floor plan");
        await owner.PressAsync("Add area");
        await owner.FillAsync("Name", "Garden");
        foreach (var _ in new[] { 1, 2 })
        {
            await owner.PressExactlyAsync("Square");
            await owner.PressExactlyAsync("Close");
        }

        await owner.PressExactlyAsync("Save");
        await owner.SeesAsync("Saved");
        await Assertions.Expect(owner.Page.Locator(".table-name")).ToHaveTextAsync(["1", "2"]);
        await owner.PictureAsync("owner-1-plan");

        await owner.GoToAsync("Menu");
        await owner.PressExactlyAsync("Enter manually");
        await owner.PressAsync("Add category");
        await SaveNamedAsync(owner, "BBQ");
        await owner.Page.Locator(".tabs").GetByText("Items").ClickAsync();
        await owner.PressExactlyAsync("Add item");
        await owner.Page.GetByLabel("Name", new() { Exact = true }).FillAsync("Seekh Kebab");
        await owner.PressAsync("Add size");
        await FillSizeAsync(owner, 0, "4 pieces", "480");
        await FillSizeAsync(owner, 1, "8 pieces", "9oo");
        await owner.PressExactlyAsync("Save");
        await owner.SeesAsync("Enter a price such as 950 or 950.50.");
        Assert.True(await owner.Page.Locator("#messages").EvaluateAsync<bool>("place => place.matches(':popover-open')"), "A message must lie over an open sheet.");
        await FillSizeAsync(owner, 1, "8 pieces", "920.50");
        await owner.PictureAsync("owner-2-dish");
        await owner.PressExactlyAsync("Save");
        await Assertions.Expect(owner.Page.Locator("dialog")).ToHaveCountAsync(0);
        await owner.Page.Locator(".tabs").GetByText("Modifiers").ClickAsync();
        await owner.PressAsync("Add modifier");
        await owner.Page.GetByLabel("Name", new() { Exact = true }).FillAsync("Raita");
        await owner.Page.GetByLabel("Price").FillAsync("60");
        await owner.ChooseAsync("BBQ");
        await owner.PressExactlyAsync("Save");
        await Assertions.Expect(owner.Page.Locator("dialog")).ToHaveCountAsync(0);
        await owner.PictureAsync("owner-3-menu");

        await owner.GoToAsync("Tables");
        await owner.PressTableAsync("2");
        await owner.PressAsync("Seekh Kebab from Rs 480");
        await owner.ChooseAsync("8 pieces");
        await owner.ChooseAsync("Raita");
        await owner.PressAsync("Add · Rs 980.50");
        await owner.PressAsync("Save order");
        await owner.SeesAsync("Order saved");
        Assert.Equal(980.50m, Assert.Single(await node.Node.Counter.AskAsync(new ListOpenOrders())).Content.Lines.Single().UnitPrice);
    }

    [Fact]
    public async Task A_changed_price_leaves_everything_else_about_a_dish_as_it_was()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var before = (await node.Node.Counter.AskAsync(new ListItems())).Single(i => i.Name == "Naan");
        var bottle = new Item(
            before.ItemId, before.Code, before.Name, "bottle", before.TaxCategory, new Money(before.Price), PriceBasis.IncludesTax, true, true,
            new Dictionary<string, string> { ["shelf"] = "3" });
        await node.Node.Counter.SendAsync(new SaveItem(bottle));

        var owner = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin);
        await owner.GoToAsync("Menu");
        await owner.PressExactlyAsync("Naan");
        await owner.Page.Locator(".size-row").GetByLabel("Price").FillAsync("45");
        await owner.PressExactlyAsync("Save");
        await owner.SeesAsync("Saved");

        var after = (await node.Node.Counter.AskAsync(new ListItems())).Single(i => i.Name == "Naan");
        Assert.Equal(before with { Price = 45, Unit = "bottle", IncludesTax = true, IsStockTracked = true, Attributes = after.Attributes }, after);
        Assert.Equal("3", after.Attributes["shelf"]);
    }

    [Fact]
    public async Task A_dish_that_the_owner_hides_disappears_from_the_tablets_at_once()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var (owner, waiter) = (await node.AddAsync("Ayesha", RestaurantNode.OwnerPin), await node.AddAsync("Sana", RestaurantNode.StaffPin));
        await waiter.PressTableAsync("1");
        await waiter.SeesAsync("Mutton Karahi");

        await owner.GoToAsync("Menu");
        await owner.PressAsync("Mutton Karahi");
        await owner.Page.GetByLabel("Active").UncheckAsync();
        await owner.PressExactlyAsync("Save");
        await Assertions.Expect(waiter.Page.GetByText("Mutton Karahi")).ToHaveCountAsync(0);

        // It is still in the owner's list, so it can come back.
        await owner.PressAsync("Mutton Karahi");
        await owner.Page.GetByLabel("Active").CheckAsync();
        await owner.PressExactlyAsync("Save");
        await waiter.SeesAsync("Mutton Karahi");
    }

    private static async Task SaveNamedAsync(Tablet tablet, string name)
    {
        await tablet.Page.GetByLabel("Name", new() { Exact = true }).FillAsync(name);
        await tablet.PressExactlyAsync("Save");
        await Assertions.Expect(tablet.Page.Locator("dialog")).ToHaveCountAsync(0);
    }

    private static async Task FillSizeAsync(Tablet tablet, int row, string name, string price)
    {
        var size = tablet.Page.Locator(".size-row").Nth(row);
        await size.GetByLabel("Size").FillAsync(name);
        await size.GetByLabel("Price").FillAsync(price);
    }
}
