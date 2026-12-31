using Microsoft.Playwright;

namespace App.Screens.Tests;

/// <summary>Dishes with a name in both languages, and parts of the menu with a colour.</summary>
[Trait("Speed", "Slow")]
public sealed class NamesAndColoursTests(Browser browser)
{
    private const string Karahi = "چکن کڑاہی";

    [Fact]
    public async Task What_an_owner_gives_a_dish_and_its_category_is_on_the_tile_and_on_the_receipt()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var owner = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin, station: "2");
        await owner.GoToAsync("Menu");
        await owner.Page.Locator(".tabs").GetByText("Categories").ClickAsync();
        await ColourAsync(owner, 0, "کڑاہی اور ہانڈی", "Red");
        await ColourAsync(owner, 1, "تندور", "Yellow");
        await ColourAsync(owner, 2, "مشروبات", "Teal");
        await owner.PictureAsync("menu-categories");
        await owner.Page.Locator(".tabs").GetByText("Items").ClickAsync();
        await owner.PressAsync("Chicken Karahi");
        await owner.FillAsync("Name in Urdu", Karahi);
        await owner.PictureAsync("names-1-dish");
        await owner.PressExactlyAsync("Save");
        await Assertions.Expect(owner.Page.Locator("dialog")).ToHaveCountAsync(0);
        await owner.SeesAsync(Karahi);
        await owner.PictureAsync("names-2-menu");

        await owner.GoToAsync("Tables");
        await owner.PressTableAsync("4");
        await Assertions.Expect(owner.Page.Locator(".sale-item.color-red", new() { HasText = Karahi })).ToHaveCountAsync(1);
        await owner.PictureAsync("names-3-order");
        await owner.FillAsync("Search the menu", "کڑاہی");
        await Assertions.Expect(owner.Page.Locator(".sale-item")).ToHaveCountAsync(1);
        await owner.PressAsync("Chicken Karahi");
        await owner.ChooseAsync("Full");
        await owner.Page.Locator("dialog .main").ClickAsync();
        await owner.PressAsync("Save order");
        await owner.SeesAsync("Order saved");
        await owner.PressExactlyAsync("Drinks مشروبات");
        await owner.PictureAsync("names-4-drinks");
        await Readable.CheckBothAsync(owner, "Table 4");
        await owner.PressExactlyAsync("اردو");
        await Assertions.Expect(owner.Page.Locator("html")).ToHaveAttributeAsync("dir", "rtl");
        await Assertions.Expect(owner.Page.GetByLabel("Search the menu")).ToHaveCountAsync(0);
        await owner.PictureAsync("names-urdu-order");
        Assert.True(await owner.Page.Locator(".groups").EvaluateAsync<bool>("bar => bar.scrollHeight <= bar.clientHeight"));
        await owner.PressExactlyAsync("English");
        await owner.PressExactlyAsync("Pay");
        await PayScreenTests.Totals(owner).Last.ClickAsync();
        await owner.PressAsync("Charge");
        await Assertions.Expect(PayScreenTests.Receipt(owner)).ToContainTextAsync(Karahi);
        await owner.PictureAsync("names-5-receipt");
    }

    private static async Task ColourAsync(Tablet owner, int category, string name, string colour)
    {
        await owner.Page.Locator(".menu-table .link").Nth(category).ClickAsync();
        await owner.FillAsync("Name in Urdu", name);
        await owner.ChooseAsync(colour);
        if (category == 0) await owner.PictureAsync("names-0-category");
        await owner.PressExactlyAsync("Save");
        await Assertions.Expect(owner.Page.Locator("dialog")).ToHaveCountAsync(0);
    }
}
