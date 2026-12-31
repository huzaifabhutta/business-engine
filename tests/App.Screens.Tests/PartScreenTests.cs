using Engine.Contracts.Devices;
using Engine.Contracts.Orders;
using Engine.Contracts.Settings;
using Microsoft.Playwright;
using Modules.Restaurant;
using Modules.Restaurant.Kitchen;

namespace App.Screens.Tests;

/// <summary>The pages of a business that does without tables or without displays.</summary>
[Trait("Speed", "Slow")]
public sealed class PartScreenTests(Browser browser)
{
    [Theory]
    [InlineData(1280, 800)]
    [InlineData(390, 844)]
    public async Task Without_table_service_the_counter_begins_with_a_new_order_and_no_page_mentions_a_table(int width, int height)
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        await node.Node.Counter.SendAsync(new SwitchPart(RestaurantModule.TableService, false));
        var counter = await node.AddAsync("Hamza", RestaurantNode.StaffPin, width, height, station: "2");
        await counter.Page.WaitForURLAsync("**/pos#/order/*");
        await Assertions.Expect(counter.Page.GetByRole(AriaRole.Link, new() { Name = "Tables", Exact = true })).ToHaveCountAsync(0);
        await counter.PressExactlyAsync("Tandoor");
        await counter.PressAsync("Roghni Naan");
        await ShowOrderAsync(counter);
        await counter.PressExactlyAsync("Takeaway");
        await Readable.CheckAsync(counter, $"parts-new-order-{width}");
        var choice = await counter.Page.Locator(".basket-choice").BoundingBoxAsync();
        Assert.InRange(choice!.Height, 44, 90);
        await Assertions.Expect(counter.Page.Locator("nav svg.icon path[d]")).ToHaveCountAsync(await counter.Page.Locator("nav svg.icon").CountAsync());
        await counter.PictureAsync($"parts-1-new-order-{width}");
        await counter.PressAsync("Save order");
        await counter.SeesAsync("Order saved");
        Assert.Equal("takeaway", Assert.Single(await node.Node.Counter.AskAsync(new ListOpenOrders())).Content.Channel);
        await Assertions.Expect(counter.Page.GetByRole(AriaRole.Button, new() { Name = "Move or merge" })).ToHaveCountAsync(0);
        await Assertions.Expect(counter.Page.GetByRole(AriaRole.Button, new() { Name = "Dine-in", Exact = true })).ToHaveCountAsync(0);

        // The next guest is a new order again.
        await counter.PressExactlyAsync("Back");
        await counter.SeesAsync("New phone order");
        await counter.GoToAsync("New order");
        await counter.PressExactlyAsync("Drinks");
        await counter.PressAsync("Mint Margarita");
        await counter.GoToAsync("Open orders");
        await Assertions.Expect(counter.Page.Locator(".cards .card")).ToHaveCountAsync(2);
        await counter.PictureAsync($"parts-2-open-orders-{width}");
        Assert.DoesNotContain("Table", await counter.Page.InnerTextAsync("body"), StringComparison.Ordinal);

        await counter.Page.GotoAsync("/office");
        await counter.SeesAsync("Reports");
        foreach (var gone in new[] { "Floor plan", "Table QR codes" })
            await Assertions.Expect(counter.Page.GetByText(gone, new() { Exact = true })).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task Every_open_page_follows_a_switch_without_a_new_start()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var waiter = await node.AddAsync("Sana", RestaurantNode.StaffPin);
        await waiter.TableCard("4").WaitForAsync();
        await node.Node.Counter.SendAsync(new SwitchPart(RestaurantModule.TableService, false));
        await waiter.PressExactlyAsync("Tandoor");
        await waiter.PressAsync("Roghni Naan");
        await waiter.GoToAsync("Open orders");
        await waiter.SeesAsync("Not saved");
        await node.Node.Counter.SendAsync(new SwitchPart(RestaurantModule.TableService, true));
        await waiter.GoToAsync("Tables");
        await waiter.TableSaysAsync("4", "Free");
        await waiter.GoToAsync("Takeaway and phone");
        await waiter.SeesAsync("Not saved");
    }

    [Fact]
    public async Task Without_the_kitchen_display_there_is_no_application_for_it_and_a_station_only_prints()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        await node.OpenKitchensAsync();
        var display = await node.AddUnknownAsync();
        await node.ConnectDisplayAsync(display);
        await display.SeesAsync("All stations");
        var owner = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin);
        await owner.Page.WaitForURLAsync("**/office");
        await node.Node.Counter.SendAsync(new SwitchPart(RestaurantModule.KitchenDisplay, false));
        await display.SeesAsync("Displays are turned off for this business.");

        await owner.Page.ReloadAsync();
        await owner.PressExactlyAsync("Apps");
        await Assertions.Expect(owner.Page.Locator("dialog a")).ToHaveTextAsync(["Waiter", "Back Office"]);
        await owner.Page.Keyboard.PressAsync("Escape");
        await owner.GoToAsync("Kitchen stations");
        await owner.PressAsync("Add station");
        await Assertions.Expect(owner.Page.Locator("dialog .check")).ToHaveCountAsync(0);
        await owner.PictureAsync("parts-3-station");
        await owner.FillAsync("Name", "Sweets");
        await owner.PressExactlyAsync("Save");
        await owner.SeesAsync("Sweets");
        Assert.Contains(await node.Node.Counter.AskAsync(new ListPlaces()), p => p is { Name: "Sweets", HasPrinter: true, HasScreen: false });

        // Another device can only be one where somebody signs in.
        var other = await node.AddUnknownAsync();
        await other.FillAsync("Device name", "Wall");
        await other.PressAsync("Request approval");
        await other.SeesAsync("Waiting for approval");
        await owner.OpenSetupAsync("Devices");
        await owner.PressExactlyAsync("Approve");
        await owner.SeesAsync("Counter code for payments");
        await Assertions.Expect(owner.Page.Locator("dialog select")).ToHaveCountAsync(0);

        // Whoever kept the old address is led on, and the display goes on by itself later.
        await owner.Page.GotoAsync("/kitchen");
        await owner.Page.WaitForURLAsync(url => !url.Contains("/kitchen", StringComparison.Ordinal));
        await node.Node.Counter.SendAsync(new SwitchPart(RestaurantModule.KitchenDisplay, true));
        await display.SeesAsync("All stations");
        Assert.Contains(await node.Node.Counter.AskAsync(new ListDevices()), d => d.Use == DeviceUse.Display);
    }

    /// <summary>On a phone, the order stands behind the menu.</summary>
    private static async Task ShowOrderAsync(Tablet tablet)
    {
        var toggle = tablet.Page.Locator(".toggle");
        if (await toggle.IsVisibleAsync()) await toggle.ClickAsync();
    }
}
