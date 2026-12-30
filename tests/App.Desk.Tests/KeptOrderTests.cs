using App.Desk.Parts;
using Engine.Contracts.Orders;

namespace App.Desk.Tests;

/// <summary>Nothing that a person typed is lost or done twice, whatever happens to the network and whoever else is working.</summary>
public sealed class KeptOrderTests
{
    [Fact]
    public async Task Two_people_change_the_same_order_and_nothing_is_lost()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        using var line = new BadLine();
        await using var sana = await Cashier.SignInAsync(node, "Sana");
        await using var hamza = await Cashier.SignInAsync(node, "Hamza", line: line);
        await SaveAsync(sana, "1", "roghni", "margarita");
        await hamza.SeesAsync("1 · Sana · 0 min · Rs 370 · ✓");
        await hamza.OpenTableAsync("1");
        await hamza.GoToAsync("Order");
        await hamza.ChooseAsync("Roghni Naan");
        await hamza.PressAsync(DeskKey.Plus);
        await hamza.AddAsync("naan");

        // Hamza does not hear yet that Sana takes one line off and adds another.
        line.Before = path => path.EndsWith("ListOpenOrders", StringComparison.Ordinal) && line.Count("ChangeOrder") == 0
            ? Task.FromException(new HttpRequestException("No network."))
            : Task.CompletedTask;
        await sana.GoToAsync("Order");
        await sana.ChooseAsync("Roghni Naan");
        await sana.PressAsync(DeskKey.Delete);
        await sana.AddAsync("margarita");
        await sana.PressAsync(DeskKey.F5);
        await sana.SeesAsync("* Order saved");

        await hamza.PressAsync(DeskKey.F5);
        await hamza.SeesAsync("* This order was also changed on another device.");
        string[] expected = ["1 · Mint Margarita · Rs 280", "1 · Mint Margarita · Rs 280", "1 · Naan · Rs 40"];
        Assert.Equal(expected, await hamza.RowsAsync("Order"));
        await sana.SeesAsync("1 · Naan · Rs 40");
        Assert.Equal(expected, await sana.RowsAsync("Order"));
        await hamza.SeesAsync("(F5 Save order)");
    }

    [Fact]
    public async Task What_is_added_while_the_order_is_being_saved_is_not_lost()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        using var line = new BadLine();
        await using var cashier = await Cashier.SignInAsync(node, "Sana", line: line);
        await cashier.OpenTableAsync("6");
        await cashier.AddAsync("roghni");
        await cashier.AddAsync("margarita");
        var (arrived, goOn) = (new TaskCompletionSource(), new TaskCompletionSource());
        line.Before = path =>
        {
            if (!path.EndsWith("PlaceOrder", StringComparison.Ordinal)) return Task.CompletedTask;
            arrived.TrySetResult();
            return goOn.Task;
        };
        await cashier.PressWithoutWaitingAsync(DeskKey.F5);
        await arrived.Task.WaitAsync(TimeSpan.FromSeconds(8), TestContext.Current.CancellationToken);

        // Saving again waits for the first time to end. Everything else goes on.
        await cashier.PressWithoutWaitingAsync(DeskKey.F5);
        await cashier.GoToAsync("Order");
        await cashier.PressWithoutWaitingAsync(DeskKey.Delete);
        await cashier.GoToAsync("Search the menu");
        await cashier.TypeAsync("roghni");
        await cashier.PressWithoutWaitingAsync(DeskKey.Enter);
        await cashier.TypeAsync("Naan");
        await cashier.PressWithoutWaitingAsync(DeskKey.Enter);
        goOn.SetResult();
        await cashier.SeesAsync("* Order saved");
        await cashier.PressAsync(DeskKey.F5);
        await cashier.SeesAsync("(F5 Save order)");
        Assert.Equal(1, line.Count("PlaceOrder"));
        var open = Assert.Single(await node.Counter.AskAsync(new ListOpenOrders()));
        Assert.Equal([("Roghni Naan", 2m), ("Naan", 1m)], open.Content.Lines.Select(l => (l.Name, l.Quantity)));
    }

    [Fact]
    public async Task An_old_answer_that_arrives_late_does_not_replace_a_newer_one()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        using var line = new BadLine();
        await using var sana = await Cashier.SignInAsync(node, "Sana", line: line);
        await using var hamza = await Cashier.SignInAsync(node, "Hamza");
        await sana.OpenTableAsync("6");
        await sana.AddAsync("roghni");

        // The list that is read because of Hamza's order is held back until Sana's own order is saved.
        var (isRead, goOn, count) = (new TaskCompletionSource(), new TaskCompletionSource(), 0);
        line.After = path =>
        {
            if (!path.EndsWith("ListOpenOrders", StringComparison.Ordinal) || Interlocked.Increment(ref count) > 1) return Task.CompletedTask;
            isRead.SetResult();
            return goOn.Task;
        };
        await SaveAsync(hamza, "2", "margarita");
        await isRead.Task.WaitAsync(TimeSpan.FromSeconds(8), TestContext.Current.CancellationToken);
        await sana.PressAsync(DeskKey.F5);
        await sana.SeesAsync("* Order saved");
        goOn.SetResult();
        await Task.Delay(300, TestContext.Current.CancellationToken);
        await sana.SeesAsync("== Table 6 ==");
        await sana.PressAsync(DeskKey.Escape);
        await sana.SeesAsync("6 · Sana · 0 min · Rs 90 · ✓");
    }

    [Fact]
    public async Task Pressing_again_after_the_answer_was_lost_does_not_do_it_twice()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        using var line = new BadLine();
        await using var cashier = await Cashier.SignInAsync(node, "Sana", line: line);
        await cashier.OpenTableAsync("5");
        await cashier.AddAsync("margarita");
        (line.Only, line.Lost) = ("PlaceOrder", 3);

        // The app must not hear that its order arrived, also not from a question that is already on its way.
        line.Before = line.After = path => path.EndsWith("ListOpenOrders", StringComparison.Ordinal) && line.Count("PlaceOrder") < 4
            ? Task.FromException(new HttpRequestException("No network."))
            : Task.CompletedTask;
        await cashier.PressAsync(DeskKey.F5);
        await cashier.SeesAsync("! No connection. Nothing was lost.");
        await cashier.PressAsync(DeskKey.Plus);
        await cashier.PressAsync(DeskKey.F5);
        await cashier.SeesAsync("* Order saved");
        Assert.Equal(["2 · Mint Margarita · Rs 560"], await cashier.RowsAsync("Order"));
        Assert.Equal(2, Assert.Single((await node.Counter.AskAsync(new ListOpenOrders())).Single().Content.Lines).Quantity);

        // A move that never arrived is not a change that waits to be saved.
        line.After = null;
        line.Before = path => path.EndsWith("ChangeOrder", StringComparison.Ordinal) ? Task.FromException(new HttpRequestException("No network.")) : Task.CompletedTask;
        await cashier.PressAsync(DeskKey.F7);
        await cashier.ChooseAsync("6");
        await cashier.PressAsync(DeskKey.Space, DeskKey.Enter);
        await cashier.SeesAsync("! No connection. Nothing was lost.");
        await cashier.PressAsync(DeskKey.Escape);
        await cashier.SeesAsync("== Table 5 ==");
        await cashier.SeesAsync("(F5 Save order)");
        line.Before = null;

        // It was cancelled, but nobody heard it. The screen finds out by itself and blames nobody.
        (line.Only, line.Lost) = ("ChangeFulfilment", 3);
        await cashier.PressAsync(DeskKey.F8);
        await cashier.TypeAsync("Guests left");
        await cashier.PressAsync(DeskKey.Enter);
        await cashier.SeesAsync("* Order cancelled");
        await cashier.SeesAsync("== Tables ==");
        Assert.Empty(await node.Counter.AskAsync(new ListOpenOrders()));
    }

    [Fact]
    public async Task Changes_that_are_not_saved_survive_a_restart_and_a_change_of_language()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        var store = new MemoryStore();
        await using (var cashier = await Cashier.SignInAsync(node, "Sana", store: store))
        {
            await SaveAsync(cashier, "2", "roghni");
            await cashier.PressAsync(DeskKey.Plus);
            await cashier.OpenTableAsync("3");
            await cashier.AddAsync("margarita");
            await cashier.PressAsync(DeskKey.Escape);
            await cashier.SeesAsync("3 · Free · 8 seats · Not saved");
        }

        await using var again = await Cashier.StartAsync(node.Node.Address, store);
        await again.SignInAsync("Sana", Cashier.StaffPin);
        await again.PressAsync(DeskKey.F12);
        await again.PressAsync(DeskKey.F12);
        await again.OpenTableAsync("2");
        Assert.Equal(["2 · Roghni Naan · Rs 180 · Not saved"], await again.RowsAsync("Order"));
        await again.PressAsync(DeskKey.F5);
        await again.SeesAsync("* Order saved");
        await again.OpenTableAsync("3");
        Assert.Equal(["1 · Mint Margarita · Rs 280 · New"], await again.RowsAsync("Order"));
        await again.PressAsync(DeskKey.F5);
        await again.SeesAsync("* Order saved");
        Assert.Equal([2m, 1m], (await node.Counter.AskAsync(new ListOpenOrders())).OrderBy(o => o.PlacedAt).Select(o => o.Content.Lines.Single().Quantity));

        // What cannot be read any more does not keep anyone from working, and is not thrown away.
        store.Write("drafts", "{ broken");
        await again.PressAsync(DeskKey.F12);
        Assert.Equal("{ broken", store.Read("drafts-unreadable"));
    }

    [Fact]
    public async Task Someone_who_has_an_order_open_hears_that_it_was_ended()
    {
        await using var node = await Cashier.OpenRestaurantAsync();
        await using var sana = await Cashier.SignInAsync(node, "Sana");
        await using var hamza = await Cashier.SignInAsync(node, "Hamza");
        await SaveAsync(sana, "1", "roghni");
        await hamza.SeesAsync("1 · Sana");
        await hamza.OpenTableAsync("1");
        await hamza.AddAsync("naan");
        await sana.PressAsync(DeskKey.F8);
        await sana.TypeAsync("Guests left");
        await sana.PressAsync(DeskKey.Enter);
        await sana.SeesAsync("* Order cancelled");
        await hamza.SeesAsync("! This order was paid, cancelled or merged on another device. Your additions were not saved.");
        await hamza.SeesAsync("== Tables ==");
        await hamza.SeesAsync("1 · Free · 4 seats\n");
    }

    private static async Task SaveAsync(Cashier cashier, string table, params string[] dishes)
    {
        await cashier.OpenTableAsync(table);
        foreach (var dish in dishes) await cashier.AddAsync(dish);
        await cashier.PressAsync(DeskKey.F5);
        await cashier.SeesAsync("* Order saved");
    }
}
