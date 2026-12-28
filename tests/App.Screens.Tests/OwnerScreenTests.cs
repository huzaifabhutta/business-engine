using Engine.Contracts.Items;
using Engine.Contracts.Orders;
using Engine.Core.Amounts;
using Engine.Core.Billing;
using Engine.Runtime.Items;
using Microsoft.Playwright;

namespace App.Screens.Tests;

[Trait("Speed", "Slow")]
public sealed class OwnerScreenTests(Browser browser)
{
    [Fact]
    public async Task An_owner_starts_with_nothing_and_makes_tables_and_a_menu_that_can_be_ordered()
    {
        await using var node = await RestaurantNode.OpenAsync(browser, isFilled: false);
        var owner = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin);
        await owner.SeesAsync("There are no tables yet.");
        await owner.GoToAsync("Table plan");
        await owner.PressAsync("New area");
        await SaveNamedAsync(owner, "Garden");
        foreach (var _ in new[] { 1, 2 })
        {
            await owner.PressExactlyAsync("New table");
            await owner.PressExactlyAsync("Save");
            await Assertions.Expect(owner.Page.Locator("dialog")).ToHaveCountAsync(0);
        }

        await Assertions.Expect(owner.Page.Locator(".table-name")).ToHaveTextAsync(["1", "2"]);
        await owner.PictureAsync("owner-1-plan");

        await owner.GoToAsync("Menu");
        await owner.PressAsync("New part");
        await SaveNamedAsync(owner, "BBQ");
        await owner.PressExactlyAsync("New dish");
        await owner.Page.GetByLabel("Name", new() { Exact = true }).FillAsync("Seekh Kebab");
        await owner.PressAsync("Add a size");
        await FillSizeAsync(owner, 0, "4 pieces", "480");
        await FillSizeAsync(owner, 1, "8 pieces", "9oo");
        await owner.PressExactlyAsync("Save");
        await owner.SeesAsync("Please type a price such as 950 or 950.50.");
        Assert.True(await owner.Page.Locator("#messages").EvaluateAsync<bool>("place => place.matches(':popover-open')"), "A message must lie over an open sheet.");
        await FillSizeAsync(owner, 1, "8 pieces", "920.50");
        await owner.PictureAsync("owner-2-dish");
        await owner.PressExactlyAsync("Save");
        await Assertions.Expect(owner.Page.Locator("dialog")).ToHaveCountAsync(0);
        await owner.PressAsync("New extra");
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
        await owner.PressAsync("Naan Rs 40");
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
        await owner.Page.GetByLabel("Shown and sold").UncheckAsync();
        await owner.PressExactlyAsync("Save");
        await Assertions.Expect(waiter.Page.GetByText("Mutton Karahi")).ToHaveCountAsync(0);

        // It is still in the owner's list, so it can come back.
        await owner.PressAsync("Mutton Karahi");
        await owner.Page.GetByLabel("Shown and sold").CheckAsync();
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
