using System.Diagnostics;
using Microsoft.Playwright;
using Modules.Restaurant.Kitchen;
using Modules.Restaurant.Tables;

namespace App.Screens.Tests;

/// <summary>What the tables tell without opening them.</summary>
[Trait("Speed", "Slow")]
public sealed class TablesScreenTests(Browser browser)
{
    [Fact]
    public async Task Staff_see_how_many_tables_are_free_and_can_show_only_their_own()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var (sana, hamza) = (await node.AddAsync("Sana", RestaurantNode.StaffPin, 600, 960), await node.AddAsync("Hamza", RestaurantNode.StaffPin));
        await sana.SeesAsync("12 free");
        await sana.PressExactlyAsync("My tables");
        await sana.SeesAsync("You have no occupied tables.");
        await sana.PressExactlyAsync("All tables");
        await OrderAsync(sana, "3", "Save order", "Tandoor", "Roghni Naan");
        await OrderAsync(hamza, "5", "Save order", "Tandoor", "Roghni Naan");
        foreach (var tablet in new[] { sana, hamza })
        {
            await tablet.SeesAsync("10 free");
            await tablet.SeesAsync("2 occupied");
        }

        await sana.PressExactlyAsync("My tables");
        await Assertions.Expect(sana.Page.Locator("[data-table]")).ToHaveCountAsync(1);
        await sana.TableSaysAsync("3", "Sana");
        await sana.SeesAsync("10 free");

        // It is still so after an order was looked at, but not for the next person.
        await sana.PressTableAsync("3");
        await sana.GoToAsync("Tables");
        await Assertions.Expect(sana.Page.Locator("[data-table]")).ToHaveCountAsync(1);
        await sana.PressAsync("Sign out");
        await sana.SignInAsync("Hamza", RestaurantNode.StaffPin);
        await Assertions.Expect(sana.Page.Locator("[data-table]")).ToHaveCountAsync(12);
    }

    [Fact]
    public async Task A_table_is_cooking_until_every_kitchen_is_done_and_then_ready_for_a_while()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        await node.OpenKitchensAsync();
        var waiter = await node.AddAsync("Sana", RestaurantNode.StaffPin, 820, 1180);
        await Assertions.Expect(waiter.Page.Locator(".sign")).ToHaveCountAsync(0);
        await OrderAsync(waiter, "3", "Send order", "Tandoor", "Roghni Naan", "Drinks", "Mint Margarita");
        await ShowsAsync("Cooking");
        var places = await node.Node.Counter.AskAsync(new ListPlaces());
        await FinishAsync(places[0], isDone: true);
        await waiter.Page.WaitForTimeoutAsync(500);
        await ShowsAsync("Cooking");
        await FinishAsync(places[1], isDone: true);
        await ShowsAsync("Ready");
        await OrderAsync(waiter, "8", "Send order", "Tandoor", "Naan");
        await Assertions.Expect(waiter.TableCard("8").Locator(".sign")).ToHaveTextAsync("Cooking");
        await waiter.PictureAsync("tables-820-cooking");

        // The kitchen pressed the wrong one.
        await FinishAsync(places[1], isDone: false);
        await ShowsAsync("Cooking");
        await FinishAsync(places[1], isDone: true);
        await ShowsAsync("Ready");

        // Nobody says when the food was brought to the table.
        await waiter.Page.Clock.SetFixedTimeAsync(DateTime.UtcNow.AddMinutes(16));
        await waiter.GoToAsync("Takeaway and phone");
        await waiter.GoToAsync("Tables");
        await waiter.TableSaysAsync("3", "16 min");
        await Assertions.Expect(waiter.TableCard("3").Locator(".sign")).ToHaveCountAsync(0);
        await Assertions.Expect(waiter.TableCard("8").Locator(".sign")).ToHaveTextAsync("Cooking");

        Task ShowsAsync(string words) => Assertions.Expect(waiter.TableCard("3").Locator(".sign")).ToHaveTextAsync(words);

        async Task FinishAsync(Place place, bool isDone) => await node.Node.Counter.SendAsync(new FinishKitchenTicket(
            (await node.Node.Counter.AskAsync(new ListKitchenTickets(place.PlaceId))).First(k => k.DoneAt is null == isDone).Number, isDone));
    }

    [Fact]
    public async Task A_tablet_shows_each_room_as_it_is_and_what_happens_in_the_other_ones()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        await node.OpenKitchensAsync();
        var plan = await node.Node.Counter.AskAsync(new ListTables());
        var roof = plan.Areas.Single(a => a.Name == "Roof").AreaId;
        var tables = plan.Tables.Where(t => t.AreaId == roof).Select(t => t.Name == "12" ? t with { Name = "Window", Place = new(600, 420, TableShape.Round, false) } : t).ToArray();
        await node.Node.Counter.SendAsync(new ArrangeArea(roof, tables, [new(Guid.NewGuid(), roof, RoomPartKind.Kitchen, 700, 60, 200, 110)], []));

        var waiter = await node.AddAsync("Sana", RestaurantNode.StaffPin, 1024, 768);
        await Assertions.Expect(waiter.Page.Locator("[data-table]")).ToHaveCountAsync(8);
        await waiter.PressExactlyAsync("Roof");
        await Assertions.Expect(waiter.Page.Locator("[data-table]")).ToHaveCountAsync(4);
        await waiter.SeesAsync("Kitchen");
        var (room, window) = ((await waiter.Page.Locator(".room").BoundingBoxAsync())!, (await waiter.TableCard("Window").BoundingBoxAsync())!);
        Assert.Equal(600 / 960f, (window.X - room.X) / room.Width, 2);
        Assert.Equal(420 / 590f, (window.Y - room.Y) / room.Height, 2);

        // The room stays open, and the food for the other one is not forgotten.
        await OrderAsync(waiter, "Window", "Send order", "Drinks", "Mint Margarita");
        await Assertions.Expect(waiter.TableCard("Window").Locator(".sign")).ToHaveTextAsync("Cooking");
        await waiter.TableSaysAsync("Window", "Rs 280");
        await waiter.PressAsync("Hall");
        await waiter.PressTableAsync("1");
        await waiter.PressExactlyAsync("Back");
        var bar = (await node.Node.Counter.AskAsync(new ListPlaces()))[1];
        await node.Node.Counter.SendAsync(new FinishKitchenTicket((await node.Node.Counter.AskAsync(new ListKitchenTickets(bar.PlaceId)))[0].Number, true));
        await waiter.PressAsync("Roof Ready");
        await Assertions.Expect(waiter.TableCard("Window").Locator(".sign")).ToHaveTextAsync("Ready");
        await waiter.PictureAsync("room-of-the-waiter");
        await Readable.CheckBothAsync(waiter, "Tables");
    }

    [Fact]
    public async Task A_table_that_was_moved_stands_in_its_new_place_on_the_tablet_within_a_second()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var plan = await node.Node.Counter.AskAsync(new ListTables());
        var hall = plan.Tables.Where(t => t.AreaId == plan.Areas[0].AreaId).ToArray();
        var waiter = await node.AddAsync("Sana", RestaurantNode.StaffPin, 1024, 768);
        await Assertions.Expect(waiter.TableCard("1")).ToBeVisibleAsync();
        var room = (await waiter.Page.Locator(".room").BoundingBoxAsync())!;
        for (var step = 1; step <= 5; step++)
        {
            Table[] moved = [.. hall.Select(t => t.Name == "1" ? t with { Place = new TablePlace(500 + (40 * step), 440, TableShape.Round, false) } : t)];
            var started = Stopwatch.GetTimestamp();
            await node.Node.Counter.SendAsync(new ArrangeArea(plan.Areas[0].AreaId, moved, [], []));
            while (Math.Abs((((await waiter.TableCard("1").BoundingBoxAsync())!.X - room.X) / room.Width) - ((500 + (40 * step)) / 960f)) > 0.01 && Stopwatch.GetElapsedTime(started) < TimeSpan.FromSeconds(3))
                await Task.Delay(10, TestContext.Current.CancellationToken);
            Assert.InRange(Stopwatch.GetElapsedTime(started), TimeSpan.Zero, TimeSpan.FromSeconds(1));
        }
    }

    [Fact]
    public async Task A_small_tablet_lists_the_tables_in_the_order_in_which_they_stand()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var plan = await node.Node.Counter.AskAsync(new ListTables());
        var (roof, tables) = (plan.Areas.Single(a => a.Name == "Roof").AreaId, plan.Tables.OrderBy(t => t.Seats).ThenBy(t => t.Name, StringComparer.Ordinal).ToArray());
        var moved = tables.Where(t => t.AreaId == roof).Select((t, i) => t with { Place = new(60 + (240 * (i % 2)), i < 2 ? 400 : 60, TableShape.Straight, false) }).ToArray();
        await node.Node.Counter.SendAsync(new ArrangeArea(roof, moved, [], []));
        var phone = await node.AddAsync("Sana", RestaurantNode.StaffPin, 600, 960);
        await Assertions.Expect(phone.Page.Locator("section").Last.Locator(".table-name")).ToHaveTextAsync([.. moved[2..].Concat(moved[..2]).Select(t => t.Name)]);
        await phone.PictureAsync("tables-of-a-small-tablet");
    }

    [Fact]
    public async Task A_takeaway_shows_once_what_it_is_and_when_it_is_ready()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        await node.OpenKitchensAsync();
        var waiter = await node.AddAsync("Sana", RestaurantNode.StaffPin);
        await waiter.GoToAsync("Takeaway and phone");
        await waiter.PressExactlyAsync("New takeaway");
        await waiter.PressExactlyAsync("Continue");
        await AddAsync(waiter, "Send order", "Drinks", "Mint Margarita");
        var card = waiter.Page.Locator(".card");
        await Assertions.Expect(card.Locator(".sign")).ToHaveTextAsync("Cooking");
        Assert.Single((await card.InnerTextAsync()).Split("Takeaway").Skip(1));
        var bar = (await node.Node.Counter.AskAsync(new ListPlaces()))[1];
        await node.Node.Counter.SendAsync(new FinishKitchenTicket((await node.Node.Counter.AskAsync(new ListKitchenTickets(bar.PlaceId)))[0].Number, true));
        await Assertions.Expect(card.Locator(".sign")).ToHaveTextAsync("Ready");
    }

    [Fact]
    public async Task The_colour_of_a_table_says_whether_it_is_occupied_ready_or_late_and_a_word_says_the_same()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        await node.OpenKitchensAsync();
        var waiter = await node.AddAsync("Sana", RestaurantNode.StaffPin);
        await Assertions.Expect(waiter.TableCard("3")).ToHaveCSSAsync("background-color", Css("sheet"));
        await OrderAsync(waiter, "3", "Send order", "Drinks", "Mint Margarita");
        var table = waiter.TableCard("3");
        await Assertions.Expect(table).ToHaveCSSAsync("background-color", Css("ink"));
        await Assertions.Expect(table.Locator(".sign")).ToHaveTextAsync("Cooking");

        // The clock of the tablet goes on, and not that of the kitchen.
        await waiter.Page.EvaluateAsync("() => { const now = Date.now; Date.now = () => now() + 31 * 60000; }");
        await waiter.GoToAsync("Takeaway and phone");
        await waiter.GoToAsync("Tables");
        await Assertions.Expect(table).ToHaveCSSAsync("background-color", Css("late"));
        await Assertions.Expect(table.Locator(".sign")).ToHaveTextAsync("Late");
        await waiter.PictureAsync("table-late");

        var bar = (await node.Node.Counter.AskAsync(new ListPlaces()))[1];
        await waiter.Page.ReloadAsync();
        await node.Node.Counter.SendAsync(new FinishKitchenTicket((await node.Node.Counter.AskAsync(new ListKitchenTickets(bar.PlaceId)))[0].Number, true));
        await Assertions.Expect(table).ToHaveCSSAsync("background-color", Css("ready"));
        await Assertions.Expect(table.Locator(".sign")).ToHaveTextAsync("Ready");

        static string Css(string name)
        {
            var (red, green, blue, _) = ScreenLook.Colour(name);
            return $"rgb({red}, {green}, {blue})";
        }
    }

    private static async Task OrderAsync(Tablet waiter, string table, string send, params string[] presses)
    {
        await waiter.PressTableAsync(table);
        await AddAsync(waiter, send, presses);
    }

    /// <summary>Presses parts of the menu and dishes, sends the order and goes back.</summary>
    private static async Task AddAsync(Tablet waiter, string send, params string[] presses)
    {
        foreach (var words in presses) await waiter.Page.Locator(".groups button, .sale-item", new() { HasText = words }).Last.ClickAsync();
        await OrderEaseTests.ShowOrderAsync(waiter);
        await waiter.PressAsync(send);
        await waiter.PressExactlyAsync("Back");
    }
}
