using Engine.Contracts.Orders;
using Engine.Contracts.Settings;
using Microsoft.Playwright;
using Modules.Restaurant;

namespace App.Screens.Tests;

/// <summary>The page where an owner switches off what the business does without.</summary>
[Trait("Speed", "Slow")]
public sealed class ModuleScreenTests(Browser browser)
{
    [Theory]
    [InlineData(390, 844)]
    [InlineData(1280, 800)]
    public async Task An_owner_reads_what_happens_without_each_part_and_switches_one_off_and_on(int width, int height)
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var owner = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin, width, height);
        await owner.OpenSetupAsync("Modules");
        await Assertions.Expect(Part(owner, "restaurant")).ToContainTextAsync("Always on");
        foreach (var (part, name, effect) in new[]
        {
            ("restaurant.tables", "Table service", "The Point of Sale starts with a new order instead of the floor plan."),
            ("restaurant.display", "Kitchen display", "Kitchen tickets are printed only."),
            ("credit", "Customer credit", "No sales on account."),
        })
        {
            await Assertions.Expect(Part(owner, part)).ToContainTextAsync(name);
            await Assertions.Expect(Part(owner, part)).ToContainTextAsync($"When switched off: {effect}");
            await Assertions.Expect(Switch(owner, part)).ToBeCheckedAsync();
        }

        await Readable.CheckBothAsync(owner, "modules");
        await owner.PictureAsync($"modules-{width}");
        await Switch(owner, "restaurant.display").ClickAsync();
        await owner.SeesAsync("Kitchen display is switched off.");
        await Assertions.Expect(Switch(owner, "restaurant.display")).Not.ToBeCheckedAsync();
        Assert.False((await PartsAsync(node)).Single(p => p.Name == RestaurantModule.KitchenDisplay).IsOn);
        await owner.PictureAsync($"modules-off-{width}");
        await Switch(owner, "restaurant.display").ClickAsync();
        await owner.SeesAsync("Kitchen display is switched on.");
        Assert.All(await PartsAsync(node), p => Assert.True(p.IsOn || p.IsModule, p.Name));
    }

    [Fact]
    public async Task A_part_that_is_in_use_names_what_is_open_and_leads_there()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var waiter = await node.AddAsync("Sana", RestaurantNode.StaffPin);
        await waiter.PressTableAsync("4");
        await waiter.PressExactlyAsync("Tandoor");
        await waiter.PressAsync("Roghni Naan");
        await waiter.PressAsync("Save order");
        await waiter.SeesAsync("Order saved");

        var owner = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin);
        await owner.OpenSetupAsync("Modules");
        await Assertions.Expect(Part(owner, "restaurant.tables")).ToContainTextAsync("Tables with open orders: 4");
        await Assertions.Expect(Switch(owner, "restaurant.tables")).ToBeDisabledAsync();
        await owner.PictureAsync("modules-in-use");
        await Part(owner, "restaurant.tables").GetByText("View", new() { Exact = true }).ClickAsync();
        await owner.TableSaysAsync("4", "Rs 90");

        // Once the guests are gone, the page lets it be switched off without being opened again.
        await owner.Page.GoBackAsync();
        await Assertions.Expect(Switch(owner, "restaurant.tables")).ToBeDisabledAsync();
        var order = Assert.Single(await node.Node.Counter.AskAsync(new ListOpenOrders()));
        await node.Node.Counter.SendAsync(new ChangeFulfilment(order.Content.OrderId, FulfilmentStatus.Cancelled, null, "They left"));
        await Assertions.Expect(Switch(owner, "restaurant.tables")).ToBeEnabledAsync();
        await Switch(owner, "restaurant.tables").ClickAsync();
        await owner.SeesAsync("Table service is switched off.");
        await Assertions.Expect(Switch(owner, "restaurant.tables")).Not.ToBeCheckedAsync();
    }

    [Fact]
    public async Task A_manager_has_no_page_for_modules()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var manager = await node.AddAsync("Hamza", RestaurantNode.StaffPin);
        await manager.GoToAsync("Settings");
        await manager.SeesAsync("Devices");
        await Assertions.Expect(manager.Page.GetByRole(AriaRole.Link, new() { Name = "Modules" })).ToHaveCountAsync(0);
    }

    private static Task<IReadOnlyList<PartInfo>> PartsAsync(RestaurantNode node) => node.Node.Counter.AskAsync(new ReadParts());

    private static ILocator Part(Tablet tablet, string name) => tablet.Page.Locator($"[data-part='{name}']");

    private static ILocator Switch(Tablet tablet, string name) => Part(tablet, name).GetByRole(AriaRole.Switch);
}
