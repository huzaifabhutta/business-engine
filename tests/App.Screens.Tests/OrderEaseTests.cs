using Engine.Contracts.Orders;
using Microsoft.Playwright;

namespace App.Screens.Tests;

/// <summary>What makes taking an order quick: few taps, and nothing in the way.</summary>
[Trait("Speed", "Slow")]
public sealed class OrderEaseTests(Browser browser)
{
    [Theory]
    [InlineData(600, 960)]
    [InlineData(1280, 800)]
    public async Task One_tap_changes_how_many_of_a_new_dish_there_are_and_the_menu_shows_the_number(int width, int height)
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var waiter = await node.AddAsync("Sana", RestaurantNode.StaffPin, width, height);
        await waiter.PressTableAsync("4");
        await waiter.PressExactlyAsync("Tandoor");
        var naan = waiter.Page.Locator(".sale-item", new() { HasText = "Roghni Naan" });
        await Assertions.Expect(naan.Locator(".sale-item-count")).ToBeHiddenAsync();
        await naan.ClickAsync();
        await Assertions.Expect(naan.Locator(".sale-item-count")).ToHaveTextAsync("1");
        await ShowOrderAsync(waiter);
        await waiter.PressExactlyAsync("One more: Roghni Naan");
        await waiter.PressExactlyAsync("One more: Roghni Naan");
        await waiter.PressExactlyAsync("One less: Roghni Naan");
        await Assertions.Expect(waiter.Lines).ToHaveCountAsync(1);
        await Assertions.Expect(waiter.Page.Locator(".line-count")).ToHaveTextAsync("2");
        await Assertions.Expect(waiter.Page.Locator(".basket .total strong")).ToHaveTextAsync("Rs 180");
        await waiter.PictureAsync($"ease-{width}-order");

        // The last one less takes the dish away.
        await waiter.PressExactlyAsync("One less: Roghni Naan");
        await waiter.PressExactlyAsync("One less: Roghni Naan");
        await Assertions.Expect(waiter.Lines).ToHaveCountAsync(0);
        await ShowOrderAsync(waiter, "Add items");
        await Assertions.Expect(naan.Locator(".sale-item-count")).ToBeHiddenAsync();
        await naan.ClickAsync();
        await ShowOrderAsync(waiter);
        await waiter.PressAsync("Save order");
        await waiter.SeesAsync("Order saved");

        // The kitchen may have begun with it by now, so changing it is no longer a single tap.
        await Assertions.Expect(waiter.Page.GetByRole(AriaRole.Button, new() { Name = "One less: Roghni Naan" })).ToHaveCountAsync(0);
        await ShowOrderAsync(waiter, "Add items");
        await naan.ClickAsync();
        await Assertions.Expect(naan.Locator(".sale-item-count")).ToHaveTextAsync("2");
        Assert.Equal(1, Assert.Single(Assert.Single(await node.Node.Counter.AskAsync(new ListOpenOrders())).Content.Lines).Quantity);
    }

    [Theory]
    [InlineData(600, 960)]
    [InlineData(820, 1180)]
    [InlineData(1280, 720)]
    public async Task No_message_covers_a_button_of_the_order(int width, int height)
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var waiter = await node.AddAsync("Sana", RestaurantNode.StaffPin, width, height);
        await waiter.PressTableAsync("4");
        await waiter.PressExactlyAsync("Tandoor");
        await waiter.PressAsync("Roghni Naan");
        await ShowOrderAsync(waiter);
        await waiter.PressAsync("Save order");
        await waiter.SeesAsync("Order saved");
        await waiter.PictureAsync($"ease-{width}-saved");
        await CheckMessageAsync(waiter);
    }

    /// <summary>Shows the longest message that there is, in both languages, and looks whether a button of the order is still free.</summary>
    internal static async Task CheckMessageAsync(Tablet waiter)
    {
        await CheckAsync("en", "This order was paid, cancelled or merged on another device. Your additions were not saved.");
        await CheckAsync("ur", "یہ آرڈر دوسری ڈیوائس پر ادا، منسوخ یا یکجا ہو چکا ہے۔ آپ کے اضافے محفوظ نہیں ہوئے۔");

        async Task CheckAsync(string language, string words) => Assert.Empty(await waiter.Page.EvaluateAsync<string[]>(
            """
            ([language, words]) => {
              const message = document.querySelector(".message");
              if (!message) return ["The message is gone."];
              [message.lang, message.textContent] = [language, words];
              const m = message.getBoundingClientRect();
              return [...document.querySelectorAll(".basket button, .toggle, .hand button")].filter(b => b.checkVisibility()).filter(b => {
                const r = b.getBoundingClientRect();
                return r.left < m.right && m.left < r.right && r.top < m.bottom && m.top < r.bottom;
              }).map(b => b.textContent);
            }
            """, new[] { language, words }));
    }

    [Fact]
    public async Task All_parts_of_a_long_menu_are_seen_at_once_on_a_tablet()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        foreach (var name in new[] { "Starters", "Barbecue", "Rice dishes", "Desserts", "Breakfast" })
            await SmallRestaurant.AddDishAsync(node.Node.Counter, await SmallRestaurant.AddGroupAsync(node.Node.Counter, name, 9), 1, $"First of {name}", (null, 100));
        var waiter = await node.AddAsync("Sana", RestaurantNode.StaffPin, 820, 1180);
        await waiter.PressTableAsync("4");
        await Assertions.Expect(waiter.Page.Locator(".groups button")).ToHaveCountAsync(8);
        foreach (var button in await waiter.Page.Locator(".groups button").AllAsync()) await Assertions.Expect(button).ToBeInViewportAsync(new() { Ratio = 1 });
    }

    /// <summary>A phone shows either the menu or the order.</summary>
    internal static async Task ShowOrderAsync(Tablet waiter, string words = "View order")
    {
        var toggle = waiter.Page.Locator(".toggle", new() { HasText = words });
        await Assertions.Expect(waiter.Page.Locator(".toggle")).ToBeAttachedAsync();
        if (await toggle.IsVisibleAsync()) await toggle.ClickAsync();
    }
}
