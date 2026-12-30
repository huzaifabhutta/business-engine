using App.Desk.Parts;
using Engine.Contracts.Cash;
using Engine.Contracts.Sales;
using Modules.Restaurant.Kitchen;
using Modules.Restaurant.Menu;

namespace App.Desk.Tests;

/// <summary>
/// The window treats a finger and a mouse alike: both press what they see. Here nobody touches a key after the computer was approved,
/// from the opening of the drawer until the day is closed.
/// </summary>
public sealed class ClickedEveningTests
{
    private const decimal Karahi = 1_800;
    private const decimal Naan = 40;

    [Fact]
    public async Task A_full_evening_without_a_keyboard_takes_orders_and_money_and_closes_the_day()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        var groups = (await node.Counter.AskAsync(new ReadMenu())).Groups;
        await node.Counter.SendAsync(new SavePlace(new Place(Guid.NewGuid(), "Main kitchen", 1, true, false, true, [.. groups.Select(g => g.GroupId)])));
        await using var cashier = await Cashier.SignInAsync(node, "Sana", station: "2");
        await cashier.ClickActionAsync("Sign out");
        await cashier.SeesAsync("Select your account");
        await cashier.ClickAsync("Select your account", "Hamza");
        await cashier.ClickDigitsAsync(Cashier.StaffPin);
        await cashier.ClickActionAsync("Sign in");
        await cashier.SeesAsync("· Hamza");

        await cashier.ClickActionAsync("Cash drawer");
        await cashier.SeesAsync("Not counted");
        await cashier.ClickActionAsync("Opening float");
        await cashier.ClickDigitsAsync("5000");
        await cashier.SeesAsync("Amount Rs 5,000");
        await cashier.ClickActionAsync("Save");
        await cashier.SeesAsync("Opening float · Counter PC");

        // The sums are worked out here, not by the program.
        var cash = 5_000m;
        foreach (var (table, naan) in new[] { ("4", 1), ("6", 3), ("8", 2) })
        {
            await cashier.ClickActionAsync("Tables");
            await cashier.ClickAsync("Tables", table);
            await cashier.SeesAsync($"== Table {table} ==");
            await cashier.ClickAsync("Categories", "Karahi & Handi");
            await cashier.ClickAsync("Menu", "Chicken Karahi", "Full");
            await cashier.ClickAsync("Categories", "Tandoor");
            await cashier.ClickAsync("Menu", "Naan");
            for (var i = 1; i < naan; i++) await cashier.ClickActionAsync("One more");
            await cashier.ClickActionAsync("Send");
            await cashier.SeesAsync("In the kitchen");
            cash += await PayAsync(cashier, table, Karahi + (naan * Naan));
            await cashier.ClickActionAsync("Done");
            await cashier.SeesAsync("== Tables ==");
        }

        // One takeaway without a name.
        await cashier.ClickActionAsync("Takeaway and phone");
        await cashier.ClickActionAsync("New takeaway");
        await cashier.ClickActionAsync("Continue");
        await cashier.ClickAsync("Categories", "Tandoor");
        await cashier.ClickAsync("Menu", "Naan");
        await cashier.ClickActionAsync("Send");
        await cashier.ClickActionAsync("Takeaway and phone");
        await cashier.ClickAsync("Pay", "Cash");
        await cashier.ClickActionAsync("Charge");
        await cashier.SeesAsync("== Receipt LHR-2-000004 ==");
        cash += Naan * 1.16m;

        // 5,000 + 2,134.40 + 2,180.80 + 46.40 are 9,361.60, and nobody has coins below one rupee.
        Assert.Equal(9_361.60m, cash);
        await cashier.ClickActionAsync("Cash drawer");
        await cashier.ClickAsync("Drawer or employee", "Counter PC");
        await cashier.SeesAsync("== Count cash: Counter PC ==");
        foreach (var (note, pieces) in new[] { ("Rs 5,000 ×", 1), ("Rs 1,000 ×", 4), ("Rs 100 ×", 3), ("Rs 50 ×", 1), ("Rs 10 ×", 1), ("Rs 1 ×", 1) })
            await cashier.ClickPlusAsync(note, pieces);
        await cashier.SeesAsync("Counted total Rs 9,361");
        var day = (await node.Counter.AskAsync(new ReadOpenDay())).BusinessDate;
        await cashier.ClickActionAsync("Submit count");
        await cashier.ClickActionAsync("Close day");
        await cashier.ClickActionAsync("Close day");
        await cashier.SeesAsync("Rs 0.60 short");
        Assert.Equal(4, (await node.Counter.AskAsync(new ListSales(day))).Count);
        Assert.Equal(day.AddDays(1), (await node.Counter.AskAsync(new ReadOpenDay())).BusinessDate);
    }

    /// <summary>The first table pays with notes, the second by phone, and the third gets the invoice first.</summary>
    private static async Task<decimal> PayAsync(Cashier cashier, string table, decimal net)
    {
        switch (table)
        {
            case "4":
                await cashier.ClickAsync("Pay", "Cash");
                await cashier.ClickAsync("Banknotes", "Rs 1,000");
                await cashier.ClickAsync("Banknotes", "Rs 1,000");
                await cashier.ClickAsync("Banknotes", "Rs 500");
                await cashier.SeesAsync("Change due Rs 365.60");
                await cashier.ClickActionAsync("Charge");
                await cashier.SeesAsync("== Receipt LHR-2-000001 ==");
                return net * 1.16m;
            case "6":
                await cashier.ClickAsync("Pay", "Card or digital");
                await cashier.ClickActionAsync("Charge");
                await cashier.SeesAsync("== Receipt LHR-2-000002 ==");
                return 0;
            default:
                await cashier.ClickAsync("Pay", "Cash");
                await cashier.ClickActionAsync("Print invoice");
                await cashier.SeesAsync("== Receipt LHR-2-000003 ==");
                await cashier.ClickActionAsync("Done");
                await cashier.ClickAsync("Tables", table);
                await cashier.SeesAsync("== Pay: Table 8 ==");
                await cashier.ClickDigitsAsync("2500");
                await cashier.SeesAsync("Change due Rs 319.20");
                await cashier.ClickActionAsync("Charge");
                await cashier.SeesAsync("Payment received.");
                return net * 1.16m;
        }
    }
}
