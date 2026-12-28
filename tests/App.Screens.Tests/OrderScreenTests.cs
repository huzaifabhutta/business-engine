using Engine.Contracts.Orders;
using Microsoft.Playwright;

namespace App.Screens.Tests;

[Trait("Speed", "Slow")]
public sealed class OrderScreenTests(Browser browser)
{
    [Theory]
    [InlineData(1280, 800, "desktop")]
    [InlineData(820, 1180, "tablet")]
    public async Task A_waiter_opens_a_table_orders_adds_moves_and_joins(int width, int height, string device)
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var tablet = await node.AddAsync("Sana", RestaurantNode.StaffPin, width, height);
        await tablet.PictureAsync($"{device}-1-tables-free");
        var (first, second) = ((await tablet.TableCard("1").BoundingBoxAsync())!, (await tablet.TableCard("2").BoundingBoxAsync())!);
        Assert.Equal((first.Y, true), (second.Y, second.X > first.X));

        await tablet.PressTableAsync("4");
        await tablet.PressAsync("Chicken Karahi");
        await tablet.ChooseAsync("Full");
        await tablet.ChooseAsync("Boneless");
        await tablet.FillAsync("Wish for the kitchen", "Less spicy");
        await tablet.PictureAsync($"{device}-2-dish");
        await tablet.PressAsync("Add · Rs 2,050.50");
        await tablet.PressExactlyAsync("Tandoor");
        await tablet.PressAsync("Naan Rs 40");
        await tablet.PressAsync("Naan Rs 40");
        await tablet.PictureAsync($"{device}-3-order-new");
        await tablet.PressAsync("Save order");
        await tablet.SeesAsync("Order saved");

        // The guests want one more thing, and another table.
        await tablet.PressAsync("Roghni Naan");
        await tablet.PressAsync("Save order");
        await Assertions.Expect(tablet.Page.Locator(".lines .new")).ToHaveCountAsync(0);
        await tablet.PressAsync("Move or join");
        await tablet.PictureAsync($"{device}-4-move");
        await tablet.Page.Locator(".table-choices").GetByText("7", new() { Exact = true }).ClickAsync();
        await tablet.SeesAsync("Table 7");
        await tablet.PressExactlyAsync("Back");
        await Assertions.Expect(tablet.TableCard("7")).ToContainTextAsync("Rs 2,220.50");
        await Assertions.Expect(tablet.TableCard("4")).ToContainTextAsync("Free");

        await tablet.PressTableAsync("2");
        await tablet.PressExactlyAsync("Drinks");
        await tablet.PressAsync("Mint Margarita");
        await tablet.PressAsync("Save order");
        await tablet.SeesAsync("Order saved");
        await tablet.PressAsync("Move or join");
        await tablet.PressAsync("Table 7");
        await tablet.PressExactlyAsync("Join");
        await Assertions.Expect(tablet.Lines).ToHaveCountAsync(4);
        await tablet.SeesAsync("Table 7");
        await tablet.PictureAsync($"{device}-5-joined");
        await tablet.PressExactlyAsync("Back");
        await Assertions.Expect(tablet.TableCard("7")).ToContainTextAsync("Rs 2,500.50");
        await tablet.PictureAsync($"{device}-6-tables-taken");

        var open = Assert.Single(await node.Node.Counter.AskAsync(new ListOpenOrders()));
        Assert.Equal(
            ["Chicken Karahi, Full, Boneless 1 2050.5", "Naan 2 40", "Roghni Naan 1 90", "Mint Margarita 1 280"],
            open.Content.Lines.Select(l => FormattableString.Invariant($"{l.Name} {l.Quantity:0.###} {l.UnitPrice:0.##}")));
        Assert.Equal("Less spicy", open.Content.Lines[0].Attributes!["note"]);
    }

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
        await hamza.SeesAsync("No connection. Nothing is lost.");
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

    [Fact]
    public async Task Takeaway_and_phone_orders_are_taken_with_a_name_a_number_and_an_address()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var tablet = await node.AddAsync("Sana", RestaurantNode.StaffPin);
        await tablet.GoToAsync("Takeaway & phone");
        await tablet.PressAsync("New takeaway");
        await tablet.FillAsync("Name to call", "Ahmed");
        await tablet.PressAsync("Continue");
        await OrderNaanAsync(tablet);

        await tablet.PressAsync("New phone order");
        await tablet.FillAsync("Phone number or name", "0300 0000099");
        await tablet.PressAsync("New customer");
        await tablet.Page.GetByLabel("Name", new() { Exact = true }).FillAsync("Bilal");
        await tablet.ChooseAsync("Delivery");
        await tablet.FillAsync("Address", "House 5, Street 7");
        await tablet.PictureAsync("phone-order");
        await tablet.PressAsync("Continue");
        await OrderNaanAsync(tablet);

        // The next time, the number is enough.
        await tablet.PressAsync("New phone order");
        await tablet.FillAsync("Phone number or name", "0000099");
        await tablet.Page.Locator("dialog .choices").GetByText("Bilal").ClickAsync();
        await tablet.PressAsync("Continue");
        await OrderNaanAsync(tablet);
        await Assertions.Expect(tablet.Page.Locator(".card")).ToHaveCountAsync(3);
        await tablet.PictureAsync("others");

        var orders = await node.Node.Counter.AskAsync(new ListOpenOrders());
        Assert.Equal(
            ["phone Delivery House 5, Street 7 Bilal, 0300 0000099", "phone Pickup  Bilal, 0300 0000099", "takeaway Immediate  Ahmed"],
            orders.Select(o => $"{o.Content.Channel} {o.Content.Fulfilment.Method} {o.Content.Fulfilment.Address} {o.Content.Attributes!["customer"]}").Order(StringComparer.Ordinal));
        Assert.Single(orders.Select(o => o.Content.Fulfilment.ContactId).OfType<Guid>().Distinct());
    }

    [Fact]
    public async Task An_order_can_be_changed_line_by_line_and_cancelled_with_a_reason()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var tablet = await node.AddAsync("Sana", RestaurantNode.StaffPin);
        await tablet.PressTableAsync("5");
        await tablet.PressExactlyAsync("Tandoor");
        await tablet.PressAsync("Roghni Naan");
        await tablet.PressAsync("Naan Rs 40");
        await tablet.PressAsync("Save order");
        await tablet.SeesAsync("Order saved");

        await tablet.Lines.Nth(0).ClickAsync();
        await tablet.PressExactlyAsync("One more");
        await tablet.PressExactlyAsync("One more");
        await tablet.PressExactlyAsync("Change");
        await tablet.Lines.Nth(1).ClickAsync();
        await tablet.PressExactlyAsync("Remove");
        await tablet.PressAsync("Save order");
        await Assertions.Expect(tablet.Page.Locator(".lines .new")).ToHaveCountAsync(0);
        Assert.Equal((3m, 1), await ReadAsync());

        await tablet.PressAsync("Cancel order");
        await tablet.FillAsync("Why is it cancelled?", "Guests left");
        await tablet.Page.Locator("dialog button.danger").ClickAsync();
        await tablet.SeesAsync("Order cancelled");
        await Assertions.Expect(tablet.TableCard("5")).ToContainTextAsync("Free");
        Assert.Empty(await node.Node.Counter.AskAsync(new ListOpenOrders()));

        async Task<(decimal Quantity, int Lines)> ReadAsync()
        {
            var lines = Assert.Single(await node.Node.Counter.AskAsync(new ListOpenOrders())).Content.Lines;
            return (lines[0].Quantity, lines.Count);
        }
    }

    private static async Task OrderNaanAsync(Tablet tablet)
    {
        await tablet.PressExactlyAsync("Tandoor");
        await tablet.PressAsync("Roghni Naan");
        await tablet.PressAsync("Save order");
        await tablet.SeesAsync("Order saved");
        await Assertions.Expect(tablet.Page.Locator(".page-order")).ToBeVisibleAsync();
        await Assertions.Expect(tablet.Page.Locator("nav [aria-current]")).ToHaveTextAsync("Takeaway & phone");
        await tablet.PressExactlyAsync("Back");
    }
}
