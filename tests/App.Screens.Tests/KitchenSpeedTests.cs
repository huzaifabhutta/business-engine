using System.Diagnostics;
using Microsoft.Playwright;

namespace App.Screens.Tests;

/// <summary>Runs alone, because the browsers of other tests would take the computer's time.</summary>
[CollectionDefinition(nameof(KitchenSpeedTests), DisableParallelization = true)]
[Collection(nameof(KitchenSpeedTests))]
[Trait("Speed", "Slow")]
[Trait("Speed", "Measured")]
public sealed class KitchenSpeedTests(Browser browser)
{
    [Fact]
    public async Task A_new_order_is_on_the_right_kitchen_screen_within_a_second()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        await node.OpenKitchensAsync();
        var waiter = await node.AddAsync("Sana", RestaurantNode.StaffPin);
        var kitchen = await node.AddAsync("Sana", RestaurantNode.StaffPin);
        await kitchen.GoToAsync("Kitchen");
        await kitchen.SeesAsync("No open tickets.");

        for (var number = 1; number <= 5; number++)
        {
            await waiter.PressTableAsync($"{number}");
            await waiter.PressExactlyAsync("Drinks");
            await waiter.PressAsync("Mint Margarita");
            await waiter.PressExactlyAsync("Tandoor");
            await waiter.PressAsync("Roghni Naan");
            var time = Stopwatch.StartNew();
            await waiter.PressAsync("Send order");
            await Assertions.Expect(Tickets(kitchen)).ToHaveCountAsync(number, new() { Timeout = 5_000 });
            Assert.InRange(time.ElapsedMilliseconds, 0, 1_000);
            await waiter.SeesAsync("Order sent to the kitchen");
            await waiter.PressExactlyAsync("Back");
        }

        await Assertions.Expect(Tickets(kitchen).First).ToContainTextAsync("Table 1");
        await Assertions.Expect(Tickets(kitchen).First).ToContainTextAsync("Roghni Naan");
        await Assertions.Expect(Tickets(kitchen).First).Not.ToContainTextAsync("Mint Margarita");
        await kitchen.PictureAsync("kitchen-1-open");

        // The choice of the kitchen keeps its size when there are more orders than fit.
        await kitchen.Page.SetViewportSizeAsync(700, 420);
        var bar = (await kitchen.Page.GetByRole(AriaRole.Button, new() { Name = "Bar", Exact = true }).BoundingBoxAsync())!;
        var row = (await kitchen.Page.Locator(".groups").First.BoundingBoxAsync())!;
        Assert.InRange(row.Height, bar.Height, 100);
        await kitchen.Page.SetViewportSizeAsync(1280, 800);

        // The screen of the bar remembers that it hangs in the bar.
        await kitchen.PressExactlyAsync("Bar");
        await Assertions.Expect(Tickets(kitchen).First).ToContainTextAsync("Mint Margarita");
        await kitchen.Page.ReloadAsync();
        await Assertions.Expect(Tickets(kitchen).First).ToContainTextAsync("Mint Margarita");
    }

    private static ILocator Tickets(Tablet tablet) => tablet.Page.Locator(".job");
}
