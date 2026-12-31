using Engine.Contracts.Orders;
using Microsoft.Playwright;
using Modules.Restaurant.Kitchen;

namespace App.Screens.Tests;

[Trait("Speed", "Slow")]
public sealed class KitchenScreenTests(Browser browser)
{
    [Theory]
    [InlineData(1280, 800)]
    [InlineData(390, 844)]
    public async Task The_page_for_kitchen_stations_can_be_read_in_both_languages(int width, int height)
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        await node.OpenKitchensAsync();
        var owner = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin, width, height);
        await owner.GoToAsync("Kitchen stations");
        await Readable.CheckBothAsync(owner, "stations");
        await owner.PictureAsync($"stations-{width}");
        await owner.PressExactlyAsync("Main kitchen");
        await Assertions.Expect(owner.Page.GetByLabel("Drinks")).Not.ToBeCheckedAsync();
        await owner.SeesAsync("currently Bar");
        await Readable.CheckAsync(owner, "station");

        // It stays in the list when it is not used any more, but first its categories have to go somewhere else.
        await owner.Page.GetByLabel("Active").UncheckAsync();
        await owner.PressExactlyAsync("Save");
        await owner.SeesAsync("Assign its categories to another station first.");
        await owner.ChooseAsync("Karahi");
        await owner.ChooseAsync("Tandoor");
        await owner.PressExactlyAsync("Save");
        await Assertions.Expect(owner.Page.Locator(".menu-table tbody tr").First).ToContainTextAsync("Inactive");
        Assert.Equal([false, true], (await node.Node.Counter.AskAsync(new ListPlaces())).Select(p => p.IsActive));
    }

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
        Assert.DoesNotContain("No open tickets", await tablet.Page.Locator("main").InnerTextAsync());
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

        await kitchen.PressExactlyAsync("Mark ready");
        await Assertions.Expect(Tickets(kitchen)).ToHaveCountAsync(1);
        await Assertions.Expect(Tickets(second)).ToHaveCountAsync(1);
        await Assertions.Expect(Tickets(second)).ToContainTextAsync("Table 2");
        await kitchen.PictureAsync("kitchen-2-finished");
        await second.PressExactlyAsync("Recall");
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
        await waiter.SeesAsync("Already sent to the kitchen");
        await waiter.FillAsync("Reason", "Guest changed their mind");
        await waiter.FillAsync("PIN", "11112222");
        await waiter.PressExactlyAsync("Void item");
        await waiter.SeesAsync("Incorrect PIN.");
        Assert.Equal(2, await CountLinesAsync(node));
        await waiter.PictureAsync("kitchen-3-approval");
        await waiter.FillAsync("PIN", RestaurantNode.StaffPin);
        await waiter.PressExactlyAsync("Void item");
        await waiter.SeesAsync("Order sent to the kitchen");
        await Assertions.Expect(Tickets(kitchen).First).ToContainTextAsync("Cancelled. Do not prepare.");
        Assert.Equal(1, await CountLinesAsync(node));
        await kitchen.PictureAsync("kitchen-4-cancelled");

        // The manager is gone again, so the next time the waiter has to ask again.
        await Assertions.Expect(waiter.Page.Locator(".who")).ToContainTextAsync("Sana");
        await waiter.PressAsync("Cancel order");
        await waiter.FillAsync("Reason for cancellation", "Guests left");
        await waiter.Page.Locator("dialog button.danger").ClickAsync();
        await waiter.SeesAsync("Already sent to the kitchen");
        Assert.Equal("Guests left", await waiter.Page.GetByLabel("Reason", new() { Exact = true }).InputValueAsync());
        await waiter.FillAsync("PIN", RestaurantNode.StaffPin);
        await waiter.PressExactlyAsync("Void item");
        await waiter.SeesAsync("Order cancelled");
        await waiter.TableSaysAsync("3", "Free");
        await Assertions.Expect(Tickets(kitchen)).ToHaveCountAsync(4);
    }

    [Fact]
    public async Task A_manager_opens_a_kitchen_and_chooses_what_is_made_there()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var tablet = await node.AddAsync("Hamza", RestaurantNode.StaffPin);
        await tablet.GoToAsync("Kitchen");
        await tablet.SeesAsync("No kitchen station has a screen.");
        await tablet.GoToAsync("Kitchen stations");
        await tablet.PressAsync("Add station");
        await tablet.FillAsync("Name", "Main kitchen");
        await tablet.ChooseAsync("Karahi");
        await tablet.ChooseAsync("Tandoor");
        await tablet.PressExactlyAsync("Save");
        await tablet.SeesAsync("Karahi & Handi, Tandoor");

        await tablet.PressAsync("Add station");
        await tablet.FillAsync("Name", "Tandoor corner");
        await tablet.SeesAsync("currently Main kitchen");
        await tablet.ChooseAsync("Tandoor");
        await tablet.Page.GetByLabel("Show orders on a screen").UncheckAsync();
        await tablet.PressExactlyAsync("Save");
        await tablet.SeesAsync("Select a screen or a printer for this station.");
        await tablet.Page.GetByLabel("Print orders").CheckAsync();
        await tablet.PictureAsync("kitchen-5-place");
        await tablet.PressExactlyAsync("Save");
        await Assertions.Expect(tablet.Page.Locator(".menu-table tbody tr")).ToHaveTextAsync(["Main kitchenKarahi & HandiScreen", "Tandoor cornerTandoorPrinter"]);
        await tablet.PictureAsync("kitchen-6-plan");

        var places = await node.Node.Counter.AskAsync(new ListPlaces());
        Assert.Equal([(true, false, 1), (false, true, 1)], places.Select(p => (p.HasScreen, p.HasPrinter, p.GroupIds.Count)));
    }

    [Fact]
    public async Task An_order_that_waits_too_long_is_seen_by_its_colour_and_its_words()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        await node.OpenKitchensAsync();
        var waiter = await node.AddAsync("Sana", RestaurantNode.StaffPin);
        var kitchen = await node.AddAsync("Sana", RestaurantNode.StaffPin, 820, 1180);
        await SendNaanAsync(waiter, "1");
        var colours = new List<string>();
        foreach (var (minutes, words) in new[] { (0, "Table 10 min"), (14, "Table 114 min"), (16, "Table 1Waiting16 min"), (29, "Table 1Waiting29 min"), (31, "Table 1Late31 min") })
        {
            await kitchen.Page.Clock.SetFixedTimeAsync(DateTime.UtcNow.AddMinutes(minutes).AddSeconds(5));
            await kitchen.GoToAsync("Tables");
            await kitchen.GoToAsync("Kitchen");
            await Assertions.Expect(kitchen.Page.Locator(".job-head")).ToHaveTextAsync(words);

            // Asked in one step, because the page may draw it again at any moment.
            colours.Add(await kitchen.Page.EvaluateAsync<string>("() => getComputedStyle(document.querySelector('.job-head')).backgroundColor"));
            if (minutes > 0) await Readable.CheckBothAsync(kitchen, $"kitchen after {minutes} minutes");
        }

        Assert.Equal((colours[0], colours[2], 3), (colours[1], colours[3], colours.Distinct().Count()));
        await kitchen.PictureAsync("kitchen-7-late");
    }

    [Fact]
    public async Task A_new_order_sounds_once_where_the_sound_is_on_and_never_for_what_was_there_before()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        await node.OpenKitchensAsync();
        var waiter = await node.AddAsync("Sana", RestaurantNode.StaffPin);
        var kitchen = await node.AddUnknownAsync();
        await kitchen.Page.AddInitScriptAsync(
            """
            window.tones = 0;
            const start = OscillatorNode.prototype.start;
            OscillatorNode.prototype.start = function (...when) { window.tones++; return start.apply(this, when); };
            """);
        await kitchen.Page.ReloadAsync();
        await node.ConnectAsync(kitchen, "Sana", RestaurantNode.StaffPin);
        await SendNaanAsync(waiter, "1");
        await kitchen.GoToAsync("Kitchen");
        await Assertions.Expect(Tickets(kitchen)).ToHaveCountAsync(1);
        await SendNaanAsync(waiter, "2");
        await Assertions.Expect(Tickets(kitchen)).ToHaveCountAsync(2);
        Assert.Equal(0, await TonesAsync());

        // Whoever turns it on hears at once how it sounds.
        await kitchen.PressExactlyAsync("Sound off");
        await kitchen.SeesAsync("Sound on");
        Assert.Equal(2, await TonesAsync());
        await SendNaanAsync(waiter, "3");
        await Assertions.Expect(Tickets(kitchen)).ToHaveCountAsync(3);
        Assert.Equal(4, await TonesAsync());

        // Finished, brought back and another place: nothing of that is a new order.
        await kitchen.Page.Locator(".job .main").First.ClickAsync();
        await Assertions.Expect(Tickets(kitchen)).ToHaveCountAsync(2);
        await kitchen.PressExactlyAsync("Recall");
        await Assertions.Expect(Tickets(kitchen)).ToHaveCountAsync(3);
        await kitchen.PressExactlyAsync("Bar");
        await kitchen.SeesAsync("No open tickets.");
        await kitchen.PressExactlyAsync("Main kitchen");
        await Assertions.Expect(Tickets(kitchen)).ToHaveCountAsync(3);
        Assert.Equal(4, await TonesAsync());

        // Another application counts from nothing, and coming back is no new order either.
        await kitchen.GoToAsync("Tables");
        await kitchen.GoToAsync("Kitchen");
        await Assertions.Expect(Tickets(kitchen)).ToHaveCountAsync(3);
        Assert.Equal(0, await TonesAsync());

        // The device remembers it, but a browser is silent until somebody touches the page.
        await kitchen.Page.ReloadAsync();
        await Assertions.Expect(Tickets(kitchen)).ToHaveCountAsync(3);
        await kitchen.SeesAsync("Sound on");
        if (await kitchen.Page.EvaluateAsync<bool>("() => new AudioContext().state !== 'running'")) await kitchen.SeesAsync("Touch the screen once");
        await kitchen.PictureAsync("kitchen-8-silent");
        await kitchen.Page.Locator("h2").First.ClickAsync();
        await Assertions.Expect(kitchen.Page.Locator(".sound-hint")).ToHaveCountAsync(0);
        await SendNaanAsync(waiter, "4");
        await Assertions.Expect(Tickets(kitchen)).ToHaveCountAsync(4);
        Assert.Equal(2, await TonesAsync());

        Task<int> TonesAsync() => kitchen.Page.EvaluateAsync<int>("() => window.tones");
    }

    [Fact]
    public async Task How_many_of_each_dish_are_to_be_made_stands_above_the_orders()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        await node.OpenKitchensAsync();
        var waiter = await node.AddAsync("Hamza", RestaurantNode.StaffPin);
        var kitchen = await node.AddAsync("Sana", RestaurantNode.StaffPin);
        await kitchen.GoToAsync("Kitchen");
        await SendAsync("1", "Roghni Naan", "Roghni Naan", "Naan");
        await Assertions.Expect(Tickets(kitchen)).ToHaveCountAsync(1);
        await Assertions.Expect(ToMake()).ToHaveCountAsync(0);
        await SendAsync("2", "Roghni Naan");
        await Assertions.Expect(ToMake()).ToHaveTextAsync(["3Roghni Naan", "1Naan"]);

        // Not made yet, so it does not have to be made any more, whether or not the kitchen pressed "Confirm".
        await waiter.PressTableAsync("2");
        await waiter.PressAsync("Cancel order");
        await waiter.FillAsync("Reason for cancellation", "Guests left");
        await waiter.Page.Locator("dialog button.danger").ClickAsync();
        await waiter.SeesAsync("Order cancelled");
        await Assertions.Expect(ToMake()).ToHaveTextAsync(["2Roghni Naan", "1Naan"]);
        await kitchen.PictureAsync("kitchen-9-to-make");
        await kitchen.PressExactlyAsync("Confirm");
        await Assertions.Expect(Tickets(kitchen)).ToHaveCountAsync(2);
        await Assertions.Expect(ToMake()).ToHaveTextAsync(["2Roghni Naan", "1Naan"]);

        // Once the first order is made, nothing of it is counted.
        await kitchen.Page.Locator(".job", new() { HasText = "Table 1" }).GetByRole(AriaRole.Button, new() { Name = "Mark ready" }).ClickAsync();
        await SendAsync("3", "Naan");
        await Assertions.Expect(ToMake()).ToHaveTextAsync(["1Naan"]);

        ILocator ToMake() => kitchen.Page.Locator(".to-make li");

        async Task SendAsync(string table, params string[] dishes)
        {
            await waiter.PressTableAsync(table);
            await waiter.PressExactlyAsync("Tandoor");
            foreach (var dish in dishes) await waiter.Page.Locator(".sale-item", new() { Has = waiter.Page.GetByText(dish, new() { Exact = true }) }).ClickAsync();
            await waiter.PressAsync("Send order");
            await waiter.PressExactlyAsync("Back");
        }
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
