using Engine.Contracts.Items;
using Engine.Contracts.Orders;
using Microsoft.Playwright;

namespace App.Screens.Tests;

[Trait("Speed", "Slow")]
public sealed class SoldOutScreenTests(Browser browser)
{
    [Fact]
    public async Task What_the_kitchen_marks_as_sold_out_cannot_be_ordered_at_any_tablet_until_it_is_brought_back()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        await node.OpenKitchensAsync();
        var waiter = await node.AddAsync("Sana", RestaurantNode.StaffPin);
        await waiter.PressTableAsync("4");
        await waiter.PressExactlyAsync("Drinks");
        await waiter.PressAsync("Mint Margarita");

        var kitchen = await node.AddAsync("Sana", RestaurantNode.StaffPin, 820, 1180);
        await kitchen.GoToAsync("Kitchen");
        await kitchen.OpenKitchenMenuAsync();
        await kitchen.PressExactlyAsync("Item availability");
        await Row(kitchen, "Mint Margarita").GetByText("Until end of day").ClickAsync();
        await Assertions.Expect(Row(kitchen, "Mint Margarita")).ToContainTextAsync("Make available");
        await Row(kitchen, "Chicken Karahi, Full").GetByText("Until further notice").ClickAsync();
        await Assertions.Expect(Row(kitchen, "Chicken Karahi, Full")).ToContainTextAsync("Make available");
        await kitchen.PictureAsync("sold-out-1-sheet");

        // Nothing moved away under the finger. The next time, what is sold out comes first.
        Assert.StartsWith("Chicken Karahi", await First(kitchen).InnerTextAsync(), StringComparison.Ordinal);
        await kitchen.PressExactlyAsync("✕");
        await kitchen.OpenKitchenMenuAsync();
        await kitchen.SeesAsync("Item availability · 2");

        // The waiter pressed nothing, and sees it at the menu and at what is not saved yet.
        await Assertions.Expect(Dish(waiter, "Mint Margarita")).ToBeDisabledAsync();
        await Assertions.Expect(waiter.Lines.First).ToContainTextAsync("Unavailable");
        await waiter.PictureAsync("sold-out-2-order");
        await waiter.PressAsync("Send order");
        await waiter.SeesAsync("This order contains unavailable items.");
        Assert.Empty(await node.Node.Counter.AskAsync(new ListOpenOrders()));
        await waiter.PressExactlyAsync("Karahi & Handi");
        await waiter.PressAsync("Chicken Karahi");
        await waiter.PictureAsync("sold-out-4-sizes");
        await Assertions.Expect(waiter.Page.Locator("dialog .segments label", new() { HasText = "Full" }).Locator("input")).ToBeDisabledAsync();
        await waiter.PressAsync("Add · Rs 950");

        await kitchen.PressAsync("Item availability · 2");
        await Row(kitchen, "Mint Margarita").WaitForAsync();
        Assert.StartsWith("Mint Margarita", await kitchen.Page.Locator("[data-dish]").Nth(3).InnerTextAsync(), StringComparison.Ordinal);
        await Row(kitchen, "Mint Margarita").GetByText("Make available").ClickAsync();
        await waiter.PressExactlyAsync("Drinks");
        await Assertions.Expect(Dish(waiter, "Mint Margarita")).ToBeEnabledAsync();
        await waiter.PressAsync("Send order");
        await waiter.SeesAsync("Order sent to the kitchen");
        var order = Assert.Single(await node.Node.Counter.AskAsync(new ListOpenOrders()));
        Assert.Equal(["Mint Margarita", "Chicken Karahi, Half"], order.Content.Lines.Select(l => l.Name));
        Assert.Null(Assert.Single(await node.Node.Counter.AskAsync(new ListSoldOut())).Until);
    }

    [Fact]
    public async Task In_urdu_the_list_of_what_is_sold_out_has_no_english_words_of_ours()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var tablet = await node.AddAsync("Sana", RestaurantNode.StaffPin, 390, 844);
        await tablet.PressAsync("اردو");
        await tablet.PressAsync("آئٹم کی دستیابی");
        await Row(tablet, "Roghni Naan").GetByText("دن کے اختتام تک").ClickAsync();
        await Assertions.Expect(Row(tablet, "Roghni Naan")).ToContainTextAsync("دستیاب کریں");
        await tablet.PictureAsync("sold-out-3-urdu");
        Assert.DoesNotContain("navailable", await tablet.Page.Locator("dialog").InnerTextAsync(), StringComparison.Ordinal);
        Assert.False(await tablet.Page.EvaluateAsync<bool>("() => { const s = document.querySelector('dialog'); return s.scrollWidth > s.clientWidth; }"), "The sheet is wider than the phone.");
    }

    private static ILocator Row(Tablet tablet, string name) => tablet.Page.Locator($"[data-dish='{name}']");

    private static ILocator First(Tablet tablet) => tablet.Page.Locator("[data-dish]").First;

    private static ILocator Dish(Tablet tablet, string name) => tablet.Page.Locator(".sale-item", new() { HasText = name });
}
