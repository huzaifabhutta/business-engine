using App.Desk.Parts;

namespace App.Desk.Tests;

/// <summary>The page of the orders without a table.</summary>
public sealed class OthersTests
{
    [Fact]
    public async Task The_bill_of_the_chosen_order_stands_beside_the_list_and_can_be_paid_from_there()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await Cashier.SignInAsync(node, "Sana", station: "2");
        await StartAsync(cashier, "Ali", "margarita", "roghni");
        await StartAsync(cashier, "Hamid", "karahi chicken");
        await cashier.PressAsync(DeskKey.F2);
        Assert.Contains("Ali · Takeaway · 0 min · 1 Mint Margarita, 1 Roghni Naan · Rs 370", await cashier.RowsAsync("Takeaway and phone"));
        await cashier.ClickAsync("Takeaway and phone", "Hamid");
        await cashier.SeesAsync("== Takeaway and phone ==");
        Assert.Equal(["1 · Chicken Karahi, Full · Rs 1,800"], await cashier.RowsAsync("Order"));
        await cashier.SeesAsync("Cash · including Rs 288 tax · Rs 2,088");
        await cashier.ClickAsync("Takeaway and phone", "Ali");
        await cashier.SeesAsync("Cash · including Rs 59.20 tax · Rs 429.20");
        await cashier.ClickAsync("Pay", "Card or digital");
        await cashier.SeesAsync("== Pay: Ali ==");
        await cashier.SeesAsync("Enter Charge Rs 399.60");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("== Receipt LHR-2-000001 ==");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("== Takeaway and phone ==");
        Assert.Single(await cashier.RowsAsync("Takeaway and phone"));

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
        await cashier.SeesAsync("== Takeaway and phone ==");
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
