using Engine.Contracts.Orders;
using Microsoft.Playwright;

namespace App.Screens.Tests;

/// <summary>Guests who sit at several tables that stand together.</summary>
[Trait("Speed", "Slow")]
public sealed class JoinTablesTests(Browser browser)
{
    [Theory]
    [InlineData(1024, 768)]
    [InlineData(390, 844)]
    public async Task New_guests_get_two_tables_and_more_of_them_later(int width, int height)
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var waiter = await node.AddAsync("Sana", RestaurantNode.StaffPin, width, height);
        await waiter.PressExactlyAsync("Join tables");
        await waiter.PressTableAsync("4");
        await Assertions.Expect(waiter.Page.Locator(".join-panel .main")).ToBeDisabledAsync();
        await waiter.PressTableAsync("3");
        await Assertions.Expect(waiter.Page.Locator(".join-names")).ToHaveTextAsync("3 + 4");
        await waiter.PictureAsync($"join-{width}-1-chosen");
        await Readable.CheckBothAsync(waiter, "Join tables");

        // Another language begins the page again.
        await waiter.PressTableAsync("4");
        await waiter.PressTableAsync("3");
        await waiter.PressExactlyAsync("Use 2 tables");
        await OrderAsync(waiter, "Tandoor", "Roghni Naan");
        await waiter.SeesAsync("Table 3 + 4");
        await waiter.PressExactlyAsync("Back");
        await waiter.TableSaysAsync("3", "Rs 90");
        await waiter.TableSaysAsync("4", "with 3");
        await waiter.PictureAsync($"join-{width}-2-tables");

        // Both tables lead to the same order.
        await waiter.PressTableAsync("4");
        await OrderEaseTests.ShowOrderAsync(waiter);
        await waiter.PressAsync("Move or merge");
        await waiter.PressTableAsync("2");
        await waiter.PressExactlyAsync("Use 3 tables");
        await OrderEaseTests.ShowOrderAsync(waiter);
        await waiter.SeesAsync("Table 2 + 3 + 4");
        Assert.Single(await node.Node.Counter.AskAsync(new ListOpenOrders()));
    }

    [Fact]
    public async Task Whoever_adds_an_occupied_table_is_told_that_the_orders_become_one()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var waiter = await node.AddAsync("Sana", RestaurantNode.StaffPin, 1024, 768);
        await waiter.PressTableAsync("5");
        await OrderAsync(waiter, "Tandoor", "Roghni Naan");
        await waiter.PressExactlyAsync("Back");
        await waiter.PressTableAsync("6");
        await OrderAsync(waiter, "Drinks", "Mint Margarita");
        await waiter.PressAsync("Move or merge");
        await waiter.PressTableAsync("5");
        await waiter.SeesAsync("Table 5 has an open order of");
        await waiter.PictureAsync("join-merge");
        await Readable.CheckBothAsync(waiter, "Tables of this order");
        await waiter.PressExactlyAsync("Cancel");
        Assert.Equal(2, (await node.Node.Counter.AskAsync(new ListOpenOrders())).Count);

        await waiter.PressAsync("Move or merge");
        await waiter.PressTableAsync("5");
        await waiter.PressExactlyAsync("Use 2 tables");
        await waiter.SeesAsync("Table 5 + 6");
        await Assertions.Expect(waiter.Lines).ToHaveCountAsync(2);
        Assert.Single(await node.Node.Counter.AskAsync(new ListOpenOrders()));
    }

    [Fact]
    public async Task A_takeaway_order_goes_to_the_guests_at_a_table()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var waiter = await node.AddAsync("Sana", RestaurantNode.StaffPin, 1024, 768);
        await waiter.PressTableAsync("5");
        await OrderAsync(waiter, "Tandoor", "Roghni Naan");
        await waiter.GoToAsync("Takeaway and phone");
        await waiter.PressExactlyAsync("New takeaway");
        await waiter.PressExactlyAsync("Continue");
        await OrderAsync(waiter, "Drinks", "Mint Margarita");
        await waiter.PressAsync("Move or merge");
        await waiter.PressTableAsync("5");
        await waiter.PressExactlyAsync("Use table 5");
        await waiter.SeesAsync("Order assigned to Table 5");
        await Assertions.Expect(waiter.Lines).ToHaveCountAsync(2);
        Assert.Equal(Modules.Restaurant.Orders.Channels.DineIn, Assert.Single(await node.Node.Counter.AskAsync(new ListOpenOrders())).Content.Channel);
    }

    private static async Task OrderAsync(Tablet tablet, string group, string dish)
    {
        await tablet.PressExactlyAsync(group);
        await tablet.PressAsync(dish);
        await OrderEaseTests.ShowOrderAsync(tablet);
        await tablet.PressAsync("Save order");
        await tablet.SeesAsync("Order saved");
    }
}
