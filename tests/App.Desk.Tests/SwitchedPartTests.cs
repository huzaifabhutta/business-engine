using App.Desk.Parts;
using Engine.Contracts.Orders;
using Engine.Contracts.Settings;
using Modules.Restaurant;

namespace App.Desk.Tests;

/// <summary>A business that does without tables or without displays.</summary>
public sealed class SwitchedPartTests
{
    [Fact]
    public async Task Without_table_service_the_app_begins_with_a_new_order_and_goes_on_with_the_next_one_after_a_sale()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await node.Counter.SendAsync(new SwitchPart(RestaurantModule.TableService, false));
        await using var cashier = await Cashier.SignInAsync(node, "Sana", station: "2");
        await cashier.SeesAsync("== Dine-in ==");
        Assert.Equal(["New order", "Open orders"], (await cashier.LookAsync(d => d.Navigation.Select(a => a.Label).ToArray()))[..2]);
        await cashier.DoesNotSeeAsync("Move or merge");
        await cashier.DoesNotSeeAsync("Table");

        await cashier.AddAsync("roghni");
        await cashier.PressAsync(DeskKey.F7);
        await cashier.SeesAsync("== Takeaway ==");
        await cashier.PressAsync(DeskKey.F7);
        await cashier.SeesAsync("== Dine-in ==");
        await cashier.PressAsync(DeskKey.F7);
        await cashier.PressAsync(DeskKey.F5);
        await cashier.SeesAsync("* Order saved");
        Assert.Equal("takeaway", Assert.Single(await node.Counter.AskAsync(new ListOpenOrders())).Content.Channel);

        // Where it will be eaten was said when it was saved.
        await cashier.PressInVainAsync(DeskKey.F7);
        await cashier.PressAsync(DeskKey.F6);
        await cashier.SeesAsync("== Pay: Takeaway ==");
        await cashier.PressAsync(DeskKey.F5, DeskKey.Enter);
        await cashier.SeesAsync("== Receipt LHR-2-000001 ==");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("== Dine-in ==");
        Assert.Empty(await cashier.RowsAsync("Order"));

        // An order that waits is on the other page, and Escape leads there.
        await cashier.AddAsync("margarita");
        await cashier.PressAsync(DeskKey.Escape);
        await cashier.SeesAsync("== Open orders ==");
        Assert.Contains("Not saved", Assert.Single(await cashier.RowsAsync("Open orders")), StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_open_app_follows_when_table_service_is_switched_off_and_on_and_keeps_what_nobody_saved_yet()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await Cashier.SignInAsync(node, "Sana");
        await cashier.PressAsync(DeskKey.F2, DeskKey.F5);
        await cashier.TypeAsync("Ali");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.AddAsync("roghni");
        await node.Counter.SendAsync(new SwitchPart(RestaurantModule.TableService, false));
        await cashier.SeesAsync("== Dine-in ==");
        await cashier.SeesAsync("· Sana");
        await cashier.PressAsync(DeskKey.F2);
        Assert.StartsWith("Ali", Assert.Single(await cashier.RowsAsync("Open orders")), StringComparison.Ordinal);

        await node.Counter.SendAsync(new SwitchPart(RestaurantModule.TableService, true));
        await cashier.SeesAsync("== Tables ==");
        await cashier.SeesAsync("Hall · 7 · Free · 4 seats");
    }
}
