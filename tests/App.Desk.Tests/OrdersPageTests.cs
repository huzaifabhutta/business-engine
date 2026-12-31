using App.Desk.Parts;
using App.Site.Tests;
using Modules.Restaurant.Kitchen;
using Modules.Restaurant.Menu;

namespace App.Desk.Tests;

/// <summary>The page with all open orders, and the menu beside it.</summary>
public sealed class OrdersPageTests
{
    [Fact]
    public async Task The_bill_of_the_chosen_order_stands_beside_the_list_and_can_be_paid_from_there()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await Cashier.SignInAsync(node, "Sana", station: "2");
        await StartAsync(cashier, "Ali", "margarita", "roghni");
        await StartAsync(cashier, "Hamid", "karahi chicken");
        await cashier.PressAsync(DeskKey.F2);
        Assert.Contains("Ali · Takeaway · 0 min · 1 Mint Margarita, 1 Roghni Naan · Rs 370", await cashier.RowsAsync("Orders"));
        await cashier.ClickAsync("Orders", "Hamid");
        await cashier.SeesAsync("== Orders ==");
        Assert.Equal(["1 · Chicken Karahi, Full · Rs 1,800"], await cashier.RowsAsync("Order"));
        await cashier.SeesAsync("Cash · including Rs 288 tax · Rs 2,088");
        await cashier.ClickAsync("Orders", "Ali");
        await cashier.SeesAsync("Cash · including Rs 59.20 tax · Rs 429.20");
        await cashier.ClickAsync("Pay", "Card or digital");
        await cashier.SeesAsync("== Pay: Ali ==");
        await cashier.SeesAsync("Enter Charge Rs 399.60");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("== Receipt LHR-2-000001 ==");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("== Orders ==");
        Assert.Single(await cashier.RowsAsync("Orders"));

        // The keyboard opens the chosen one.
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("== Hamid ==");
    }

    [Fact]
    public async Task An_order_that_nobody_sent_yet_shows_its_bill_and_takes_no_money()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await Cashier.SignInAsync(node, "Sana", station: "2");
        await cashier.PressAsync(DeskKey.F2, DeskKey.F5);
        await cashier.TypeAsync("Ali");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.AddAsync("roghni");
        await cashier.PressAsync(DeskKey.F2);
        await cashier.SeesAsync("Card or digital · including Rs 7.20 tax · Rs 97.20");
        await cashier.ClickAsync("Pay", "Cash");
        await cashier.SeesAsync("! Save the order first.");
        await cashier.SeesAsync("== Orders ==");
    }

    [Fact]
    public async Task Every_open_order_is_listed_with_its_state_and_a_paid_one_stays_until_its_food_was_handed_over()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        var place = await OpenKitchenAsync(node);
        await using var cashier = await Cashier.SignInAsync(node, "Sana", station: "2");
        await cashier.OpenTableAsync("4");
        await cashier.AddAsync("roghni");
        await cashier.PressAsync(DeskKey.F5);
        await StartAsync(cashier, "Ali", "margarita");
        await StartAsync(cashier, "Hamid", "roghni");
        await cashier.PressAsync(DeskKey.F2);
        await cashier.SeesAsync("Table 4 · Sana · Cooking · 0 min · 1 Roghni Naan · Rs 90");
        Assert.Equal(
            [("Takeaway and phone", "Ali"), ("Takeaway and phone", "Hamid"), ("Tables", "Table 4")],
            await cashier.LookAsync(d => d.Screen.Parts.OfType<ListPart>().First().Rows.Select(r => (r.Group!, r.Title)).ToArray()));
        Assert.Equal(3, await CountAsync(cashier));

        // Ali pays while his drink is still being made.
        await cashier.ClickAsync("Orders", "Ali");
        await cashier.ClickAsync("Pay", "Card or digital");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("== Receipt ");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("Ali · Takeaway · Cooking · 0 min · 1 Mint Margarita · Paid");
        Assert.Equal(3, await CountAsync(cashier));
        await cashier.ClickAsync("Orders", "Ali");
        await cashier.SeesAsync("== Orders ==");
        Assert.Equal(["1 · Mint Margarita"], await cashier.RowsAsync("Order"));
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("(Enter Mark served)");
        await cashier.PressAsync(DeskKey.Escape);

        // It is ready, and he takes it.
        var drink = (await node.Counter.AskAsync(new ListKitchenTickets(place))).Single(t => t.Guests.Customer == "Ali");
        await node.Counter.SendAsync(new FinishKitchenTicket(drink.Number, true));
        await cashier.SeesAsync("Ali · Takeaway · Ready · 0 min · 1 Mint Margarita · Paid");
        await cashier.PressAsync(DeskKey.Enter, DeskKey.Enter);
        await cashier.DoesNotSeeAsync("Ali · Takeaway");
        Assert.Equal(2, await CountAsync(cashier));

        // From here one also comes back here, even from a table.
        await cashier.ClickAsync("Orders", "Table 4");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("== Table 4 ==");
        await cashier.PressAsync(DeskKey.Escape);
        await cashier.SeesAsync("== Orders ==");
    }

    private static Task<int?> CountAsync(Cashier cashier) => cashier.LookAsync(d => d.Navigation.Single(a => a.Key == DeskKey.F2).Count);

    private static async Task<Guid> OpenKitchenAsync(TestNode node)
    {
        var groups = (await node.Counter.AskAsync(new ReadMenu())).Groups;
        return await node.Counter.SendAsync(new SavePlace(new Place(Guid.NewGuid(), "Main kitchen", 1, true, false, true, [.. groups.Select(g => g.GroupId)])));
    }

    private static async Task StartAsync(Cashier cashier, string name, params string[] dishes)
    {
        await cashier.PressAsync(DeskKey.F2, DeskKey.F5);
        await cashier.TypeAsync(name);
        await cashier.PressAsync(DeskKey.Enter);
        foreach (var dish in dishes)
        {
            await cashier.AddAsync(dish);
            if (dish.StartsWith("karahi", StringComparison.Ordinal)) await cashier.PressAsync(DeskKey.Right, DeskKey.Enter);
        }

        await cashier.PressAsync(DeskKey.F5);
        await cashier.SeesAsync("* Order s");
    }
}
