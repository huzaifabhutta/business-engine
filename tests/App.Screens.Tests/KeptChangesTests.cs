using Engine.Contracts.Orders;
using Microsoft.Playwright;

namespace App.Screens.Tests;

/// <summary>Nothing that a person typed is lost or done twice, whatever happens to the network and whoever else is working.</summary>
[Trait("Speed", "Slow")]
public sealed class KeptChangesTests(Browser browser)
{
    [Fact]
    public async Task Two_waiters_change_the_same_order_and_nothing_is_lost()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var (sana, hamza) = (await node.AddAsync("Sana", RestaurantNode.StaffPin), await node.AddAsync("Hamza", RestaurantNode.StaffPin, 820, 1180));
        await sana.PressTableAsync("1");
        await sana.PressExactlyAsync("Tandoor");
        await sana.PressAsync("Roghni Naan");
        await sana.PressAsync("Save order");
        await sana.SeesAsync("Order saved");

        // Hamza has the order open while Sana saves something else.
        await hamza.PressTableAsync("1");
        await Assertions.Expect(hamza.Lines).ToHaveCountAsync(1);
        await hamza.PressExactlyAsync("Drinks");
        await hamza.PressAsync("Mint Margarita");
        await hamza.Page.Context.SetOfflineAsync(true);
        await sana.PressAsync("Naan Rs 40");
        await sana.PressAsync("Save order");
        await Assertions.Expect(sana.Page.Locator(".lines .new")).ToHaveCountAsync(0);
        await hamza.PressAsync("Save order");
        await hamza.SeesAsync("No connection. Nothing was lost.");
        await hamza.PictureAsync("no-connection");
        await hamza.Page.Context.SetOfflineAsync(false);
        await hamza.PressAsync("Save order");

        await Assertions.Expect(hamza.Lines).ToHaveCountAsync(3);
        await Assertions.Expect(sana.Lines).ToHaveCountAsync(3);
        var open = Assert.Single(await node.Node.Counter.AskAsync(new ListOpenOrders()));
        Assert.Equal(["Roghni Naan", "Naan", "Mint Margarita"], open.Content.Lines.Select(l => l.Name));
    }

    [Fact]
    public async Task What_a_waiter_adds_while_the_order_is_being_saved_is_not_lost()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var tablet = await node.AddAsync("Sana", RestaurantNode.StaffPin);
        var (arrived, goOn) = (new TaskCompletionSource(), new TaskCompletionSource());
        await tablet.Page.RouteAsync("**/PlaceOrder", async route =>
        {
            arrived.TrySetResult();
            await goOn.Task;
            await route.ContinueAsync();
        });
        await tablet.PressTableAsync("6");
        await tablet.PressExactlyAsync("Tandoor");
        await tablet.PressAsync("Roghni Naan");
        await tablet.PressAsync("Save order");
        await arrived.Task.WaitAsync(TimeSpan.FromSeconds(8), TestContext.Current.CancellationToken);

        // One more of the same, and something else, while the first answer is still on its way.
        await tablet.PressAsync("Roghni Naan");
        await tablet.PressAsync("Naan Rs 40");
        goOn.SetResult();
        await tablet.SeesAsync("Order saved");
        await Assertions.Expect(tablet.Lines).ToHaveCountAsync(2);
        await tablet.PressAsync("Save order");
        await Assertions.Expect(tablet.Page.Locator(".lines .new")).ToHaveCountAsync(0);

        var open = Assert.Single(await node.Node.Counter.AskAsync(new ListOpenOrders()));
        Assert.Equal([("Roghni Naan", 2m), ("Naan", 1m)], open.Content.Lines.Select(l => (l.Name, l.Quantity)));
    }

    [Fact]
    public async Task An_old_answer_that_arrives_late_does_not_replace_a_newer_one()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var (sana, hamza) = (await node.AddAsync("Sana", RestaurantNode.StaffPin), await node.AddAsync("Hamza", RestaurantNode.StaffPin));
        await sana.PressTableAsync("6");
        await sana.PressExactlyAsync("Tandoor");
        await sana.PressAsync("Roghni Naan");

        // The list that Sana's tablet reads because of Hamza's order is held back until Sana's own order is saved.
        var (isRead, goOn, isDelivered, count) = (new TaskCompletionSource(), new TaskCompletionSource(), new TaskCompletionSource(), 0);
        await sana.Page.RouteAsync("**/ListOpenOrders", async route =>
        {
            var isFirst = Interlocked.Increment(ref count) == 1;
            var answer = await route.FetchAsync();
            if (isFirst)
            {
                isRead.SetResult();
                await goOn.Task;
            }

            await route.FulfillAsync(new() { Response = answer });
            if (isFirst) isDelivered.SetResult();
        });
        await hamza.PressTableAsync("2");
        await hamza.PressExactlyAsync("Drinks");
        await hamza.PressAsync("Mint Margarita");
        await hamza.PressAsync("Save order");
        await isRead.Task.WaitAsync(TimeSpan.FromSeconds(8), TestContext.Current.CancellationToken);
        await sana.PressAsync("Save order");
        await sana.SeesAsync("Order saved");
        goOn.SetResult();
        await isDelivered.Task.WaitAsync(TimeSpan.FromSeconds(8), TestContext.Current.CancellationToken);

        // Long enough for the page to have used the old list.
        await sana.Page.WaitForTimeoutAsync(300);
        await Assertions.Expect(sana.Page.Locator(".page-order")).ToBeVisibleAsync();
        await Assertions.Expect(sana.Lines).ToHaveCountAsync(1);
        await sana.PressExactlyAsync("Back");
        await Assertions.Expect(sana.TableCard("6")).ToContainTextAsync("Rs 90");
    }

    [Fact]
    public async Task Pressing_again_after_the_answer_was_lost_does_not_do_it_twice()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var tablet = await node.AddAsync("Sana", RestaurantNode.StaffPin);
        await tablet.PressTableAsync("5");
        await tablet.PressExactlyAsync("Drinks");
        await tablet.PressAsync("Mint Margarita");
        await tablet.PressAsync("Save order");
        await tablet.SeesAsync("Order saved");

        // The engine carries it out, but the tablet never hears about it, however often it asks by itself.
        List<string> ids = [];
        await tablet.Page.RouteAsync("**/ChangeFulfilment", async route =>
        {
            ids.Add(await route.Request.HeaderValueAsync("X-Command-Id") ?? "none");
            if (ids.Count > 3)
            {
                await route.ContinueAsync();
                return;
            }

            await route.FetchAsync();
            await route.AbortAsync();
        });
        await tablet.PressAsync("Cancel order");
        await tablet.FillAsync("Reason for cancellation", "Guests left");
        await tablet.Page.Locator("dialog button.danger").ClickAsync();
        await tablet.SeesAsync("No connection. Nothing was lost.");
        await tablet.Page.Locator("dialog button.danger").ClickAsync();
        await tablet.SeesAsync("Order cancelled");
        Assert.Equal((4, 1), (ids.Count, ids.Distinct().Count()));
        Assert.Empty(await node.Node.Counter.AskAsync(new ListOpenOrders()));
    }

    [Fact]
    public async Task Changes_that_are_not_saved_survive_when_the_tablet_restarts()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var tablet = await node.AddAsync("Sana", RestaurantNode.StaffPin);
        await tablet.PressTableAsync("3");
        await tablet.PressExactlyAsync("Drinks");
        await tablet.PressAsync("Mint Margarita");
        await tablet.PressExactlyAsync("Back");
        await Assertions.Expect(tablet.TableCard("3")).ToContainTextAsync("Not saved");

        await tablet.Page.ReloadAsync();
        await tablet.PressTableAsync("3");
        await Assertions.Expect(tablet.Lines).ToHaveCountAsync(1);
        await tablet.PressAsync("Save order");
        await tablet.SeesAsync("Order saved");
        Assert.Single(await node.Node.Counter.AskAsync(new ListOpenOrders()));
    }
}
