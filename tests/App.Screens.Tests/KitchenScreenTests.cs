using System.Diagnostics;
using Engine.Contracts.Orders;
using Microsoft.Playwright;
using Modules.Restaurant.Kitchen;

namespace App.Screens.Tests;

[Trait("Speed", "Slow")]
public sealed class KitchenScreenTests(Browser browser)
{
    [Fact]
    public async Task An_answer_that_comes_after_someone_left_the_page_does_not_cover_the_next_one()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        await node.OpenKitchensAsync();
        var tablet = await node.AddAsync("Sana", RestaurantNode.StaffPin);
        var (asked, answer) = (new TaskCompletionSource(), new TaskCompletionSource());
        await tablet.Page.RouteAsync("**/restaurant.ListKitchenTickets", async route =>
        {
            asked.TrySetResult();
            await answer.Task;
            await route.ContinueAsync();
        });
        await tablet.GoToAsync("Kitchen");
        await asked.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        await tablet.GoToAsync("Tables");
        await Assertions.Expect(tablet.TableCard("1")).ToBeVisibleAsync();
        var late = tablet.Page.WaitForResponseAsync("**/restaurant.ListKitchenTickets");
        answer.SetResult();
        await (await late).FinishedAsync();
        await tablet.Page.WaitForTimeoutAsync(300);
        await Assertions.Expect(tablet.TableCard("1")).ToBeVisibleAsync();
        Assert.DoesNotContain("Nothing to make", await tablet.Page.Locator("main").InnerTextAsync());
    }

    [Fact]
    public async Task A_new_order_is_on_the_right_kitchen_screen_within_a_second()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        await node.OpenKitchensAsync();
        var waiter = await node.AddAsync("Sana", RestaurantNode.StaffPin);
        var kitchen = await node.AddAsync("Sana", RestaurantNode.StaffPin);
        await kitchen.GoToAsync("Kitchen");
        await kitchen.SeesAsync("Nothing to make at the moment.");

        for (var number = 1; number <= 5; number++)
        {
            await waiter.PressTableAsync($"{number}");
            await waiter.PressExactlyAsync("Drinks");
            await waiter.PressAsync("Mint Margarita");
            await waiter.PressExactlyAsync("Tandoor");
            await waiter.PressAsync("Roghni Naan");
            var time = Stopwatch.StartNew();
            await waiter.PressAsync("Send order");
            await Assertions.Expect(Tickets(kitchen)).ToHaveCountAsync(number, new() { Timeout = 5_000 });
            Assert.InRange(time.ElapsedMilliseconds, 0, 1_000);
            await waiter.SeesAsync("Order sent to the kitchen");
            await waiter.PressExactlyAsync("Back");
        }

        await Assertions.Expect(Tickets(kitchen).First).ToContainTextAsync("Table 1");
        await Assertions.Expect(Tickets(kitchen).First).ToContainTextAsync("Roghni Naan");
        await Assertions.Expect(Tickets(kitchen).First).Not.ToContainTextAsync("Mint Margarita");
        await kitchen.PictureAsync("kitchen-1-open");

        // The choice of the kitchen keeps its size when there are more orders than fit.
        await kitchen.Page.SetViewportSizeAsync(700, 420);
        var bar = (await kitchen.Page.GetByRole(AriaRole.Button, new() { Name = "Bar", Exact = true }).BoundingBoxAsync())!;
        var row = (await kitchen.Page.Locator(".groups").First.BoundingBoxAsync())!;
        Assert.InRange(row.Height, bar.Height, 100);
        await kitchen.Page.SetViewportSizeAsync(1280, 800);

        // The screen of the bar remembers that it hangs in the bar.
        await kitchen.PressExactlyAsync("Bar");
        await Assertions.Expect(Tickets(kitchen).First).ToContainTextAsync("Mint Margarita");
        await kitchen.Page.ReloadAsync();
        await Assertions.Expect(Tickets(kitchen).First).ToContainTextAsync("Mint Margarita");
    }

    [Fact]
    public async Task A_finished_ticket_leaves_every_screen_and_can_be_brought_back()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        await node.OpenKitchensAsync();
        var waiter = await node.AddAsync("Sana", RestaurantNode.StaffPin);
        var (kitchen, second) = (await node.AddAsync("Sana", RestaurantNode.StaffPin), await node.AddAsync("Sana", RestaurantNode.StaffPin));
        await kitchen.GoToAsync("Kitchen");
        await second.GoToAsync("Kitchen");
        await SendNaanAsync(waiter, "1");
        await SendNaanAsync(waiter, "2");
        await Assertions.Expect(Tickets(kitchen)).ToHaveCountAsync(2);

        await kitchen.PressExactlyAsync("Done");
        await Assertions.Expect(Tickets(kitchen)).ToHaveCountAsync(1);
        await Assertions.Expect(Tickets(second)).ToHaveCountAsync(1);
        await Assertions.Expect(Tickets(second)).ToContainTextAsync("Table 2");
        await kitchen.PictureAsync("kitchen-2-finished");
        await second.PressExactlyAsync("Bring back");
        await Assertions.Expect(Tickets(kitchen)).ToHaveCountAsync(2);
        await Assertions.Expect(Tickets(kitchen).First).ToContainTextAsync("Table 1");
    }

    [Fact]
    public async Task A_waiter_takes_off_a_sent_dish_only_with_a_reason_and_the_pin_of_a_manager()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        await node.OpenKitchensAsync();
        var waiter = await node.AddAsync("Sana", RestaurantNode.StaffPin);
        var kitchen = await node.AddAsync("Sana", RestaurantNode.StaffPin);
        await kitchen.GoToAsync("Kitchen");
        await SendNaanAsync(waiter, "3");
        await waiter.PressTableAsync("3");
        await waiter.PressAsync("Roghni Naan");
        await waiter.PressAsync("Send order");
        await Assertions.Expect(Tickets(kitchen)).ToHaveCountAsync(2);

        await waiter.Lines.First.ClickAsync();
        await waiter.PressExactlyAsync("Remove");
        await waiter.PressAsync("Send order");
        await waiter.SeesAsync("The kitchen already has this");
        await waiter.FillAsync("Why is it taken off?", "Guest changed their mind");
        await waiter.FillAsync("PIN", "11112222");
        await waiter.PressExactlyAsync("Take it off");
        await waiter.SeesAsync("This PIN is not right.");
        Assert.Equal(2, await CountLinesAsync(node));
        await waiter.PictureAsync("kitchen-3-approval");
        await waiter.FillAsync("PIN", RestaurantNode.StaffPin);
        await waiter.PressExactlyAsync("Take it off");
        await waiter.SeesAsync("Order sent to the kitchen");
        await Assertions.Expect(Tickets(kitchen).First).ToContainTextAsync("Cancelled. Do not make this.");
        Assert.Equal(1, await CountLinesAsync(node));
        await kitchen.PictureAsync("kitchen-4-cancelled");

        // The manager is gone again, so the next time the waiter has to ask again.
        await Assertions.Expect(waiter.Page.Locator(".who")).ToContainTextAsync("Sana");
        await waiter.PressAsync("Cancel order");
        await waiter.FillAsync("Why is it cancelled?", "Guests left");
        await waiter.Page.Locator("dialog button.danger").ClickAsync();
        await waiter.SeesAsync("The kitchen already has this");
        Assert.Equal("Guests left", await waiter.Page.GetByLabel("Why is it taken off?").InputValueAsync());
        await waiter.FillAsync("PIN", RestaurantNode.StaffPin);
        await waiter.PressExactlyAsync("Take it off");
        await waiter.SeesAsync("Order cancelled");
        await Assertions.Expect(waiter.TableCard("3")).ToContainTextAsync("Free");
        await Assertions.Expect(Tickets(kitchen)).ToHaveCountAsync(4);
    }

    [Fact]
    public async Task A_manager_opens_a_kitchen_and_chooses_what_is_made_there()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var tablet = await node.AddAsync("Hamza", RestaurantNode.StaffPin);
        await tablet.GoToAsync("Kitchen");
        await tablet.SeesAsync("No kitchen or bar has a screen yet.");
        await tablet.GoToAsync("Table plan");
        await tablet.PressAsync("New kitchen or bar");
        await tablet.FillAsync("Name", "Main kitchen");
        await tablet.ChooseAsync("Karahi");
        await tablet.ChooseAsync("Tandoor");
        await tablet.PressExactlyAsync("Save");
        await tablet.SeesAsync("Karahi & Handi, Tandoor");

        await tablet.PressAsync("New kitchen or bar");
        await tablet.FillAsync("Name", "Tandoor corner");
        await tablet.SeesAsync("now: Main kitchen");
        await tablet.ChooseAsync("Tandoor");
        await tablet.Page.GetByLabel("Shows orders on a screen").UncheckAsync();
        await tablet.PressExactlyAsync("Save");
        await tablet.SeesAsync("Please choose a screen or a printer.");
        await tablet.Page.GetByLabel("Prints orders").CheckAsync();
        await tablet.PictureAsync("kitchen-5-place");
        await tablet.PressExactlyAsync("Save");
        await Assertions.Expect(tablet.Page.Locator(".rows .row")).ToHaveTextAsync(["Main kitchenKarahi & HandiScreen", "Tandoor cornerTandoorPrinter"]);
        await tablet.PictureAsync("kitchen-6-plan");

        var places = await node.Node.Counter.AskAsync(new ListPlaces());
        Assert.Equal([(true, false, 1), (false, true, 1)], places.Select(p => (p.HasScreen, p.HasPrinter, p.GroupIds.Count)));
    }

    private static ILocator Tickets(Tablet tablet) => tablet.Page.Locator(".job");

    private static async Task<int> CountLinesAsync(RestaurantNode node) =>
        Assert.Single(await node.Node.Counter.AskAsync(new ListOpenOrders())).Content.Lines.Count;

    private static async Task SendNaanAsync(Tablet waiter, string table)
    {
        await waiter.PressTableAsync(table);
        await waiter.PressExactlyAsync("Tandoor");
        await waiter.PressAsync("Roghni Naan");
        await waiter.PressAsync("Send order");
        await waiter.SeesAsync("Order sent to the kitchen");
        await waiter.PressExactlyAsync("Back");
    }
}
