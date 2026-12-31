using Engine.Contracts.Items;
using Engine.Contracts.Orders;
using Engine.Core.Amounts;
using Engine.Core.Billing;
using Engine.Runtime.Items;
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
        answer.SetResult();
        await tablet.Page.WaitForTimeoutAsync(500);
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
        await Assertions.Expect(Ready(second)).ToContainTextAsync("Table 1");
        await Assertions.Expect(Tickets(second)).ToContainTextAsync("Table 2");
        await kitchen.PictureAsync("kitchen-2-finished");
        await RecallAsync(second);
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
        foreach (var (minutes, words) in new[] { (0, "0 min"), (14, "14 min"), (16, "16 min"), (29, "29 min"), (31, "Late · 31 min"), (65, "Late · 1 h 5 min") })
        {
            await kitchen.Page.Clock.SetFixedTimeAsync(DateTime.UtcNow.AddMinutes(minutes).AddSeconds(5));
            await kitchen.GoToAsync("Tables");
            await kitchen.GoToAsync("Kitchen");
            await Assertions.Expect(kitchen.Page.Locator(".job-head")).ToHaveTextAsync($"Table 1Sana · Main kitchen{words}");

            // Asked in one step, because the page may draw it again at any moment.
            colours.Add(await kitchen.Page.EvaluateAsync<string>("() => getComputedStyle(document.querySelector('.job-time')).backgroundColor"));
            if (minutes > 0) await Readable.CheckBothAsync(kitchen, $"kitchen after {minutes} minutes");
        }

        Assert.Equal((colours[0], colours[2], colours[4], 3), (colours[1], colours[3], colours[5], colours.Distinct().Count()));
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
        await kitchen.OpenKitchenMenuAsync();
        await kitchen.PressExactlyAsync("Sound off");
        await kitchen.SeesAsync("Sound on");
        await kitchen.CloseSheetAsync();
        Assert.Equal(2, await TonesAsync());
        await SendNaanAsync(waiter, "3");
        await Assertions.Expect(Tickets(kitchen)).ToHaveCountAsync(3);
        Assert.Equal(4, await TonesAsync());

        // Finished, brought back and another place: nothing of that is a new order.
        await kitchen.Page.Locator(".job .main").First.ClickAsync();
        await Assertions.Expect(Tickets(kitchen)).ToHaveCountAsync(2);
        await RecallAsync(kitchen);
        await Assertions.Expect(Tickets(kitchen)).ToHaveCountAsync(3);
        await kitchen.SetInKitchenAsync("Station", "Bar");
        await kitchen.SeesAsync("No open tickets.");
        await kitchen.SetInKitchenAsync("Station", "Main kitchen");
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
    public async Task How_many_of_each_dish_are_to_be_made_is_counted_in_the_menu()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        await node.OpenKitchensAsync();
        var waiter = await node.AddAsync("Hamza", RestaurantNode.StaffPin);
        var kitchen = await node.AddAsync("Sana", RestaurantNode.StaffPin);
        await kitchen.GoToAsync("Kitchen");
        await SendAsync("1", "Roghni Naan", "Roghni Naan", "Naan");
        await Assertions.Expect(Tickets(kitchen)).ToHaveCountAsync(1);
        await OpenTotalsAsync(kitchen);
        await Assertions.Expect(ToMake()).ToHaveTextAsync(["2Roghni Naan", "1Naan"]);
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
        await kitchen.CloseSheetAsync();
        await kitchen.PressExactlyAsync("Confirm");
        await Assertions.Expect(Tickets(kitchen)).ToHaveCountAsync(2);
        await OpenTotalsAsync(kitchen);
        await Assertions.Expect(ToMake()).ToHaveTextAsync(["2Roghni Naan", "1Naan"]);

        // Once the first order is made, nothing of it is counted.
        await kitchen.CloseSheetAsync();
        await kitchen.Page.Locator(".job", new() { HasText = "Table 1" }).GetByRole(AriaRole.Button, new() { Name = "Mark ready" }).ClickAsync();
        await SendAsync("3", "Naan");
        await OpenTotalsAsync(kitchen);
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

    [Fact]
    public async Task Items_are_crossed_off_one_by_one_and_the_last_one_finishes_the_ticket()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        await NameInUrduAsync(node, "Roghni Naan", "روغنی نان");
        await node.OpenKitchensAsync();
        var waiter = await node.AddAsync("Hamza", RestaurantNode.StaffPin);
        var kitchen = await node.AddUnknownAsync();
        await node.ConnectDisplayAsync(kitchen);
        await waiter.PressTableAsync("1");
        await waiter.PressAsync("Chicken Karahi");
        await waiter.ChooseAsync("Full");
        await waiter.PressAsync("Add · Rs");
        await waiter.PressExactlyAsync("Tandoor");
        await waiter.PressAsync("Roghni Naan");
        await waiter.PressAsync("Send order");
        var (items, toMake) = (kitchen.Page.Locator(".job li button"), kitchen.Page.Locator(".to-make li"));
        await Assertions.Expect(items).ToHaveCountAsync(2);
        await kitchen.SeesAsync("روغنی نان");
        await kitchen.PictureAsync("kitchen-10-both");
        await Readable.CheckBothAsync(kitchen, "kitchen display");

        // Whoever cooks sees what and how many, and never what it costs.
        Assert.DoesNotMatch("Rs|روپے|1,800|90", await kitchen.Page.Locator(".kitchen").InnerTextAsync());
        await items.Last.ClickAsync();
        await Assertions.Expect(items.Last).ToHaveAttributeAsync("aria-pressed", "true");
        await OpenTotalsAsync(kitchen);
        await Assertions.Expect(toMake).ToHaveCountAsync(1);

        // The screen still knows it after it was switched off and on, and a mistake is touched again.
        await kitchen.Page.ReloadAsync();
        await Assertions.Expect(items.Last).ToHaveAttributeAsync("aria-pressed", "true");
        await kitchen.PictureAsync("kitchen-11-crossed");
        await items.Last.ClickAsync();
        await OpenTotalsAsync(kitchen);
        await Assertions.Expect(toMake).ToHaveCountAsync(2);
        await kitchen.CloseSheetAsync();
        await items.Last.ClickAsync();
        await items.First.ClickAsync();
        await kitchen.SeesAsync("No open tickets.");

        await RecallAsync(kitchen);
        await Assertions.Expect(items).ToHaveCountAsync(2);
        foreach (var item in await items.AllAsync()) await Assertions.Expect(item).ToHaveAttributeAsync("aria-pressed", "false");

        // Not everybody in a kitchen reads the same language. The screen remembers which one it is.
        await kitchen.SetInKitchenAsync("Item names", "English");
        await Assertions.Expect(items.Last).ToHaveTextAsync("1Roghni Naan");
        await kitchen.SetInKitchenAsync("Item names", "Urdu");
        await Assertions.Expect(items.Last).ToHaveTextAsync("1روغنی نان");
        await Assertions.Expect(items.First).ToContainTextAsync("Chicken Karahi");
        await kitchen.Page.ReloadAsync();
        await Assertions.Expect(items.Last).ToHaveTextAsync("1روغنی نان");
    }

    [Fact]
    public async Task What_is_ready_waits_beside_the_cooking_until_somebody_served_it()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        await node.OpenKitchensAsync();
        var waiter = await node.AddAsync("Hamza", RestaurantNode.StaffPin);
        var kitchen = await node.AddUnknownAsync();
        await node.ConnectDisplayAsync(kitchen);
        await waiter.PressTableAsync("1");
        await waiter.PressExactlyAsync("Tandoor");
        await waiter.PressAsync("Roghni Naan");
        await waiter.PressExactlyAsync("Drinks");
        await waiter.PressAsync("Mint Margarita");
        await waiter.PressAsync("Send order");

        // A new screen shows every station, and says which one makes what.
        await Assertions.Expect(Tickets(kitchen)).ToHaveCountAsync(2);
        await Ticket("Main kitchen").GetByRole(AriaRole.Button, new() { Name = "Mark ready" }).ClickAsync();
        await Assertions.Expect(Tickets(kitchen)).ToHaveCountAsync(1);
        await Assertions.Expect(Ready(kitchen)).ToHaveCountAsync(1);
        await Assertions.Expect(Ready(kitchen)).ToContainTextAsync("Roghni Naan");
        await Assertions.Expect(Ready(kitchen).Locator(".job-rest")).ToHaveTextAsync("1 of 2 ready");
        await kitchen.PictureAsync("kitchen-12-pass");
        await Readable.CheckBothAsync(kitchen, "ready to serve");

        // The rest of the order comes from the bar and stands with it.
        await Ticket("Bar").GetByRole(AriaRole.Button, new() { Name = "Mark ready" }).ClickAsync();
        await kitchen.SeesAsync("No open tickets.");
        await Assertions.Expect(Ready(kitchen)).ToHaveCountAsync(1);
        await Assertions.Expect(Ready(kitchen).Locator("li")).ToHaveCountAsync(2);
        await Assertions.Expect(Ready(kitchen).Locator(".job-rest")).ToHaveCountAsync(0);

        // A station sees only what it made itself.
        await kitchen.SetInKitchenAsync("Station", "Bar");
        await Assertions.Expect(Ready(kitchen).Locator("li")).ToHaveTextAsync(["1Mint Margarita"]);
        await kitchen.SetInKitchenAsync("Station", "All stations");
        await Assertions.Expect(Ready(kitchen).Locator("li")).ToHaveCountAsync(2);
        await kitchen.PressExactlyAsync("Mark served");
        await kitchen.SeesAsync("No orders are ready.");
        Assert.Empty(await node.Node.Counter.AskAsync(new ListUnservedTickets()));

        // Pressed too early: first it was not served after all, and then it was not even ready.
        await RecallAsync(kitchen);
        await Assertions.Expect(Ready(kitchen).Locator("li")).ToHaveCountAsync(2);
        await RecallAsync(kitchen);
        await Assertions.Expect(Tickets(kitchen)).ToHaveCountAsync(1);

        ILocator Ticket(string station) => kitchen.Page.Locator(".board-cooking .job", new() { HasText = station });
    }

    [Fact]
    public async Task A_phone_shows_one_column_of_the_board_at_a_time_and_several_orders_fit()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        await node.OpenKitchensAsync();
        var waiter = await node.AddAsync("Sana", RestaurantNode.StaffPin);
        var kitchen = await node.AddAsync("Sana", RestaurantNode.StaffPin, 390, 844);
        await kitchen.GoToAsync("Kitchen");
        for (var table = 1; table <= 5; table++) await SendNaanAsync(waiter, $"{table}");
        await Assertions.Expect(Tickets(kitchen)).ToHaveCountAsync(5);
        await kitchen.PictureAsync("kitchen-14-phone");
        await Readable.CheckBothAsync(kitchen, "kitchen on a phone");
        var last = (await Tickets(kitchen).Last.BoundingBoxAsync())!;
        Assert.InRange(last.Y + last.Height, 0, 844);

        await kitchen.PressExactlyAsync("Mark ready");
        await kitchen.PressExactlyAsync("Ready to serve 1");
        await Assertions.Expect(Ready(kitchen)).ToBeVisibleAsync();
        await Assertions.Expect(Tickets(kitchen).First).ToBeHiddenAsync();
        await kitchen.PictureAsync("kitchen-15-phone-ready");
        await kitchen.PressExactlyAsync("Mark served");
        await kitchen.SeesAsync("No orders are ready.");
        await kitchen.PressExactlyAsync("Cooking 4");
        await Assertions.Expect(Tickets(kitchen).First).ToBeVisibleAsync();

        await kitchen.OpenKitchenMenuAsync();
        await kitchen.PictureAsync("kitchen-16-menu");
        await Readable.CheckAsync(kitchen, "menu of the kitchen");
        await kitchen.PressExactlyAsync("Sign out");
        await kitchen.SeesAsync("Select your account");
    }

    [Theory]
    [InlineData(1280, 800)]
    [InlineData(1024, 600)]
    [InlineData(800, 1280)]
    public async Task Everything_on_the_wall_is_large_enough_for_a_finger(int width, int height)
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        await node.OpenKitchensAsync();
        var waiter = await node.AddAsync("Sana", RestaurantNode.StaffPin);
        var kitchen = await node.AddAsync("Sana", RestaurantNode.StaffPin, width, height);
        await kitchen.GoToAsync("Kitchen");
        for (var table = 1; table <= 5; table++) await SendNaanAsync(waiter, $"{table}");
        await Assertions.Expect(Tickets(kitchen)).ToHaveCountAsync(5);
        await kitchen.PictureAsync($"kitchen-13-{width}");

        // Nothing is left over below it.
        var display = (await kitchen.Page.Locator(".kitchen").BoundingBoxAsync())!;
        Assert.InRange(display.Y + display.Height, height - 1, height + 1);
        var small = await kitchen.Page.EvaluateAsync<string[]>(
            "() => [...document.querySelectorAll('.kitchen button')].filter(b => b.checkVisibility() && (b.getBoundingClientRect().height < 43.5 || b.getBoundingClientRect().width < 43.5)).map(b => b.textContent)");
        Assert.Empty(small);
    }

    private static ILocator Tickets(Tablet tablet) => tablet.Page.Locator(".board-cooking .job");

    private static ILocator Ready(Tablet tablet) => tablet.Page.Locator(".board-ready .job");

    private static async Task OpenTotalsAsync(Tablet kitchen)
    {
        await kitchen.OpenKitchenMenuAsync();
        await kitchen.PressExactlyAsync("To prepare");
    }

    /// <summary>Brings back what was finished last.</summary>
    private static async Task RecallAsync(Tablet kitchen)
    {
        await kitchen.OpenKitchenMenuAsync();
        await kitchen.PressExactlyAsync("Recall");
        await kitchen.Page.Locator("dialog").GetByRole(AriaRole.Button, new() { Name = "Recall" }).First.ClickAsync();
        await Assertions.Expect(kitchen.Page.Locator("dialog[open]")).ToHaveCountAsync(0);
    }

    private static async Task NameInUrduAsync(RestaurantNode node, string name, string urdu)
    {
        var item = (await node.Node.Counter.AskAsync(new ListItems())).Single(i => i.Name == name);
        await node.Node.Counter.SendAsync(new SaveItem(new Item(
            item.ItemId, item.Code, item.Name, item.Unit, item.TaxCategory, new Money(item.Price), PriceBasis.ExcludesTax, item.IsStockTracked, true,
            new Dictionary<string, string> { [ItemAttributes.SecondName] = urdu })));
    }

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
