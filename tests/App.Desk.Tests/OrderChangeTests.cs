using App.Desk.Parts;
using Engine.Contracts.Orders;
using Modules.Restaurant.Kitchen;
using Modules.Restaurant.Menu;

namespace App.Desk.Tests;

public sealed class OrderChangeTests
{
    [Fact]
    public async Task An_order_is_changed_line_by_line_and_cancelled_with_a_reason()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await Cashier.SignInAsync(node, "Sana");
        await SaveOrderAsync(cashier, "4", "roghni", "margarita", "naan");
        await cashier.GoToAsync("Order");
        await cashier.ChooseAsync("Mint Margarita");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.PressAsync(DeskKey.Up);
        await cashier.GoToAsync("Wish for the kitchen");
        await cashier.TypeAsync("No ice");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("2 · Mint Margarita · No ice · Rs 560 · Not saved");

        // Back to how it was is no change.
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.TypeAsync("1");
        await cashier.GoToAsync("Wish for the kitchen");
        await cashier.ReplaceAsync("");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("(F5 Save order)");
        await cashier.PressAsync(DeskKey.Plus);
        await cashier.ChooseAsync("Roghni Naan");
        await cashier.PressAsync(DeskKey.Delete);
        await cashier.PressAsync(DeskKey.F7);
        await cashier.SeesAsync("! Please save the order first.");
        await cashier.PressAsync(DeskKey.F5);
        await cashier.SeesAsync("* Order saved");
        var order = Assert.Single(await node.Counter.AskAsync(new ListOpenOrders()));
        Assert.Equal([("Mint Margarita", 2m), ("Naan", 1m)], order.Content.Lines.Select(l => (l.Name, l.Quantity)));

        await cashier.PressAsync(DeskKey.F8);
        await cashier.PressInVainAsync(DeskKey.Enter);
        await cashier.PressAsync(DeskKey.Escape);
        await cashier.SeesAsync("== Table 4 ==");
        await cashier.PressAsync(DeskKey.F8);
        await cashier.TypeAsync("Guests left");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("* Order cancelled");
        await cashier.SeesAsync("4 · Free");
        Assert.Empty(await node.Counter.AskAsync(new ListOpenOrders()));
    }

    [Fact]
    public async Task Guests_move_to_a_free_table_and_two_orders_become_one()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await Cashier.SignInAsync(node, "Sana");
        await SaveOrderAsync(cashier, "4", "roghni");
        await SaveOrderAsync(cashier, "5", "margarita");
        await cashier.PressAsync(DeskKey.F7);
        await cashier.ChooseAsync("9");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("* Moved to Table 9");
        await cashier.SeesAsync("== Table 9 ==");
        await cashier.PressAsync(DeskKey.F7, DeskKey.PageDown);
        await cashier.SeesAsync("* Join with another order · Table 4 · Rs 90");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("Everything goes to Table 4 as one order.");
        await cashier.SeesAsync("1 × Mint Margarita");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("* Joined with Table 4");
        await cashier.SeesAsync("== Table 4 ==");
        Assert.Equal(2, (await cashier.RowsAsync("Order")).Length);
        var order = Assert.Single(await node.Counter.AskAsync(new ListOpenOrders()));
        Assert.Equal(["Roghni Naan", "Mint Margarita"], order.Content.Lines.Select(l => l.Name));
        await cashier.PressAsync(DeskKey.Escape);
        await cashier.SeesAsync("9 · Free");
    }

    [Fact]
    public async Task What_the_kitchen_has_started_is_taken_off_only_with_a_reason_and_the_pin_of_a_manager()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        var menu = await node.Counter.AskAsync(new ReadMenu());
        await node.Counter.SendAsync(new SavePlace(new Place(Guid.NewGuid(), "Kitchen", 1, true, false, true, [.. menu.Groups.Select(g => g.GroupId)])));
        await using var cashier = await Cashier.SignInAsync(node, "Sana");
        await cashier.OpenTableAsync("4");
        await cashier.AddAsync("roghni");
        await cashier.AddAsync("margarita");
        await cashier.SeesAsync("F5 Send order");
        await cashier.PressAsync(DeskKey.F5);
        await cashier.SeesAsync("* Order sent to the kitchen");
        await cashier.GoToAsync("Order");
        await cashier.ChooseAsync("Roghni Naan");
        await cashier.PressAsync(DeskKey.Delete, DeskKey.F5);
        await cashier.SeesAsync("== The kitchen already has this ==");
        await cashier.TypeAsync("Wrong dish");
        await cashier.GoToAsync("Manager");
        await cashier.SeesAsync("* Hamza");
        await cashier.GoToAsync("PIN");
        await cashier.PressInVainAsync(DeskKey.Enter);
        await cashier.TypeAsync("99999999");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("! This PIN is not right.");
        await cashier.TypeAsync(Cashier.StaffPin);
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("* Order sent to the kitchen");
        Assert.Null(await cashier.LookAsync(d => d.Dialog));
        Assert.Equal("Sample Business · Sana", await cashier.LookAsync(d => d.Heading));
        Assert.Equal("Mint Margarita", Assert.Single((await node.Counter.AskAsync(new ListOpenOrders())).Single().Content.Lines).Name);

        // The same for the whole order, and the reason is not asked twice.
        await cashier.PressAsync(DeskKey.F8);
        await cashier.TypeAsync("Guests left");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("[Guests left]");
        await cashier.GoToAsync("PIN");
        await cashier.TypeAsync(Cashier.StaffPin);
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("* Order cancelled");
        await cashier.SeesAsync("== Tables ==");
        Assert.Empty(await node.Counter.AskAsync(new ListOpenOrders()));
    }

    private static async Task SaveOrderAsync(Cashier cashier, string table, params string[] dishes)
    {
        await cashier.OpenTableAsync(table);
        foreach (var dish in dishes) await cashier.AddAsync(dish);
        await cashier.PressAsync(DeskKey.F5);
        await cashier.SeesAsync("* Order saved");
    }
}
