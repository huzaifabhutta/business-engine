using App.Desk.Parts;
using Engine.Contracts.Customers;
using Engine.Contracts.Orders;
using Engine.Contracts.Security;
using Modules.Restaurant.Tables;

namespace App.Desk.Tests;

public sealed class OrderTests
{
    [Fact]
    public async Task A_table_is_served_with_the_keyboard_alone()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await Cashier.SignInAsync(node, "Sana");
        await cashier.SeesAsync("Hall · 7 · Free · 4 seats");
        Assert.Equal("Tables", await cashier.LookAsync(d => d.Screen.Title));

        // A number that begins like another one, and one that does not exist.
        await cashier.TypeAsync("99");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("! Nothing found.");
        await cashier.PressAsync(DeskKey.Escape);
        var roof = (await node.Counter.AskAsync(new ListTables())).Areas[^1];
        foreach (var name in new[] { "R10", "R1" }) await node.Counter.SendAsync(new SaveTable(new Table(Guid.NewGuid(), roof.AreaId, name, 4, true)));
        await cashier.SeesAsync("R1 · Free");
        await cashier.OpenTableAsync("R1");
        await cashier.PressAsync(DeskKey.Escape);
        await cashier.OpenTableAsync("12");

        await cashier.AddAsync("roghni");
        await cashier.PressAsync(DeskKey.Plus, DeskKey.Plus);
        await cashier.PressAsync(DeskKey.Minus);
        await cashier.TypeAsync("karahi chick");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("== Chicken Karahi ==");
        await cashier.PressAsync(DeskKey.Right);
        await cashier.GoToAsync("Extras");
        await cashier.PressAsync(DeskKey.Space, DeskKey.Down, DeskKey.Space, DeskKey.Space);
        await cashier.SeesAsync("Boneless · + Rs 250.50 · ✓");
        await cashier.GoToAsync("Quantity");
        await cashier.TypeAsync("2");
        await cashier.GoToAsync("Wish for the kitchen");
        await cashier.TypeAsync("Less spicy");
        await cashier.SeesAsync("Rs 4,101");
        await cashier.PressAsync(DeskKey.Enter);
        Assert.Equal(["2 · Roghni Naan · Rs 180 · New", "2 · Chicken Karahi, Full, Boneless · Less spicy · Rs 4,101 · New"], await cashier.RowsAsync("Order"));
        await cashier.SeesAsync("Total before tax Rs 4,281");

        await cashier.PressAsync(DeskKey.F5);
        await cashier.SeesAsync("* Order saved");
        Assert.DoesNotContain("New", string.Concat(await cashier.RowsAsync("Order")), StringComparison.Ordinal);
        var order = Assert.Single(await node.Counter.AskAsync(new ListOpenOrders()));
        Assert.Equal(("dine-in", $"{node.Staff[StaffRole.Operator]}"), (order.Content.Channel, order.Content.Attributes!["waiter"]));
        Assert.Equal([("Roghni Naan", 2m, 90m), ("Chicken Karahi, Full, Boneless", 2m, 2_050.50m)], order.Content.Lines.Select(l => (l.Name, l.Quantity, l.UnitPrice)));

        await cashier.PressAsync(DeskKey.Escape);
        await cashier.SeesAsync("* Roof · 12 · Sana · 0 min · Rs 4,281 · ✓");
    }

    [Fact]
    public async Task Dishes_are_found_with_the_arrows_too_and_parts_of_the_menu_with_page_down()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await Cashier.SignInAsync(node, "Sana");
        await cashier.PressAsync(DeskKey.Right, DeskKey.Enter);
        await cashier.SeesAsync("== Table 2 ==");
        Assert.Equal(3, (await cashier.RowsAsync("Menu")).Length);
        await cashier.PressAsync(DeskKey.PageDown);
        Assert.Equal(["Naan", "Roghni Naan"], (await cashier.RowsAsync("Menu")).Select(r => r.Split(" · ")[0]));
        await cashier.PressAsync(DeskKey.Down, DeskKey.Enter, DeskKey.Enter);
        Assert.Equal(["2 · Roghni Naan · Rs 180 · New"], await cashier.RowsAsync("Order"));

        // The next table begins with the same part of the menu, and Enter in an empty field adds nothing.
        await cashier.OpenTableAsync("3");
        Assert.Equal(2, (await cashier.RowsAsync("Menu")).Length);
        await cashier.PressInVainAsync(DeskKey.Enter);
        await cashier.TypeAsync("pizza");
        await cashier.SeesAsync("Nothing found.");
        await cashier.PressInVainAsync(DeskKey.Enter);
        await cashier.PressAsync(DeskKey.Escape);
        await cashier.SeesAsync("== Table 3 ==");
        await cashier.PressAsync(DeskKey.Escape);
        await cashier.SeesAsync("2 · Free · 4 seats · Not saved");

        // The same dish with another wish is made differently.
        await cashier.OpenTableAsync("4");
        foreach (var wish in new[] { "Less spicy", "", "Less spicy" })
        {
            await cashier.AddAsync("paneer");
            await cashier.GoToAsync("Wish for the kitchen");
            await cashier.TypeAsync(wish);
            await cashier.PressAsync(DeskKey.Enter);
        }

        Assert.Equal(["2 · Paneer Handi, Half · Less spicy · Rs 1,780 · New", "1 · Paneer Handi, Half · Rs 890 · New"], await cashier.RowsAsync("Order"));
    }

    [Fact]
    public async Task Takeaway_and_phone_orders_are_taken_with_a_name_a_number_and_an_address()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await node.Counter.SendAsync(new SaveContact(Guid.NewGuid(), "Bilal", "0300 1234567"));
        await using var cashier = await Cashier.SignInAsync(node, "Sana");
        await cashier.PressAsync(DeskKey.F2);
        await cashier.SeesAsync("No open orders.");
        await cashier.PressAsync(DeskKey.F5);
        await cashier.TypeAsync("Ali");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("== Ali ==");
        await cashier.AddAsync("margarita");
        await cashier.PressAsync(DeskKey.F5, DeskKey.Escape);
        await cashier.SeesAsync("Ali · Takeaway · 0 min · Rs 280");

        // Someone who called before.
        await cashier.PressAsync(DeskKey.F6);
        await cashier.TypeAsync("1234");
        await cashier.SeesAsync("Bilal · 0300 1234567");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.GoToAsync("Name");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("== Bilal, 0300 1234567 ==");
        await cashier.AddAsync("roghni");
        await cashier.PressAsync(DeskKey.F5, DeskKey.Escape);

        // Someone new, who wants it at home.
        await cashier.PressAsync(DeskKey.F6);
        await cashier.TypeAsync("0321 7654321");
        await cashier.SeesAsync("New customer");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.PressInVainAsync(DeskKey.Enter);
        await cashier.TypeAsync("Zara");
        await cashier.GoToAsync("Picks it up");
        await cashier.PressAsync(DeskKey.Right);
        await cashier.PressInVainAsync(DeskKey.Enter);
        await cashier.GoToAsync("Address");
        await cashier.TypeAsync("House 5, Model Town");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("== Zara, 0321 7654321 ==");
        await cashier.SeesAsync("Address House 5, Model Town");
        await cashier.AddAsync("roghni");
        await cashier.PressAsync(DeskKey.F5, DeskKey.Escape);
        await cashier.SeesAsync("Zara, 0321 7654321 · Phone order · Delivery: House 5, Model Town · 0 min · Rs 90");

        var orders = await node.Counter.AskAsync(new ListOpenOrders());
        Assert.Equal(
            [FulfilmentMethod.Immediate, FulfilmentMethod.Pickup, FulfilmentMethod.Delivery],
            orders.OrderBy(o => o.PlacedAt).Select(o => o.Content.Fulfilment.Method));
        var contacts = await node.Counter.AskAsync(new FindContacts("0321"));
        Assert.Equal(contacts.Single().ContactId, orders.Single(o => o.Content.Fulfilment.Address is not null).Content.Fulfilment.ContactId);
        Assert.Single(await node.Counter.AskAsync(new FindContacts("Bilal")));
    }
}
