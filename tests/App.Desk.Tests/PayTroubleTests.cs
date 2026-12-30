using App.Desk.Parts;

namespace App.Desk.Tests;

/// <summary>The right amount is taken once, whatever happens to the network and whoever else is working.</summary>
public sealed class PayTroubleTests
{
    [Fact]
    public async Task A_lost_answer_never_charges_twice_and_the_guest_still_gets_the_change()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        using var line = new BadLine { Only = "CompleteSale" };
        await using var cashier = await PayTests.OpenBillAsync(await Cashier.SignInAsync(node, "Sana", station: "2", line: line), "naan");
        await cashier.PressAsync(DeskKey.F5);
        await cashier.TypeAsync("50");
        line.Lost = 3;
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("== Receipt LHR-2-000001 ==");
        await cashier.SeesAsync("Change due Rs 3.60");
        Assert.Single(await PayTests.SalesAsync(node));
    }

    [Fact]
    public async Task Without_a_connection_nothing_is_taken_and_trying_again_takes_it_once()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        using var line = new BadLine();
        await using var cashier = await PayTests.OpenBillAsync(await Cashier.SignInAsync(node, "Sana", station: "2", line: line), "naan");
        await cashier.PressAsync(DeskKey.F5);
        line.Before = path => path.EndsWith("CompleteSale", StringComparison.Ordinal) ? Task.FromException(new HttpRequestException("No network.")) : Task.CompletedTask;
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("! No connection. Nothing was lost.");
        await cashier.SeesAsync("== Pay: Table 4 ==");
        Assert.Empty(await PayTests.SalesAsync(node));
        line.Before = null;
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("== Receipt LHR-2-000001 ==");
        Assert.Single(await PayTests.SalesAsync(node));
    }

    [Fact]
    public async Task A_change_by_someone_else_shows_the_new_total_before_any_money_is_taken()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        using var line = new BadLine();
        await using var cashier = await PayTests.OpenBillAsync(await Cashier.SignInAsync(node, "Sana", station: "2", line: line), "naan");
        await cashier.PressAsync(DeskKey.F5);
        var goOn = new TaskCompletionSource();
        line.Before = path => path.EndsWith("PriceSale", StringComparison.Ordinal) ? goOn.Task : Task.CompletedTask;
        await using var hamza = await Cashier.SignInAsync(node, "Hamza");
        await hamza.OpenTableAsync("4");
        await hamza.AddAsync("roghni");
        await hamza.PressAsync(DeskKey.F5);
        await cashier.SeesAsync("! This order was changed on another device.");
        await cashier.PressInVainAsync(DeskKey.Enter);
        goOn.SetResult();
        await cashier.SeesAsync("Cash · including Rs 20.80 tax · Rs 150.80");

        // The way of paying is chosen again, so nobody takes the old amount by mistake.
        await cashier.PressAsync(DeskKey.Enter);
        Assert.Empty(await PayTests.SalesAsync(node));
        await cashier.PressAsync(DeskKey.Escape);
        await cashier.SeesAsync("== Table 4 ==");
        await cashier.PressAsync(DeskKey.F6);
        await hamza.PressAsync(DeskKey.F8);
        await hamza.TypeAsync("Guests left");
        await hamza.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("! This order was paid, cancelled or merged on another device.");
        await cashier.SeesAsync("== Tables ==");
    }

    [Fact]
    public async Task A_computer_without_a_drawer_shows_both_totals_but_takes_no_money()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var cashier = await PayTests.OpenBillAsync(await Cashier.SignInAsync(node, "Sana"), "naan");
        await cashier.SeesAsync("Cash Rs 46.40 (including Rs 6.40 tax)");
        await cashier.SeesAsync("Card or digital Rs 43.20 (including Rs 3.20 tax)");
        await cashier.SeesAsync("Payments are taken at the counter.");
        await cashier.PressInVainAsync(DeskKey.F5);
        await cashier.PressInVainAsync(DeskKey.Enter);
    }

    [Fact]
    public async Task Taking_dishes_apart_again_after_a_lost_answer_splits_nothing_twice()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        using var line = new BadLine { Only = "SplitOrder" };
        await using var cashier = await PayTests.OpenBillAsync(await Cashier.SignInAsync(node, "Sana", station: "2", line: line), "naan", "roghni");
        await cashier.PressAsync(DeskKey.F8, DeskKey.Plus);
        await cashier.SeesAsync("Cash Rs 46.40");
        line.Lost = 3;
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("! No connection. Nothing was lost.");
        await cashier.SeesAsync("Subtotal Rs 90");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("Cash · including Rs 6.40 tax · Rs 46.40");
        await cashier.PressAsync(DeskKey.F1);
        await cashier.SeesAsync("4 · 2 orders · 0 min · Rs 130 · ✓");
        var orders = await node.Counter.AskAsync(new Engine.Contracts.Orders.ListOpenOrders());
        Assert.Equal(["Naan", "Roghni Naan"], orders.Select(o => Assert.Single(o.Content.Lines).Name).Order());
    }
}
