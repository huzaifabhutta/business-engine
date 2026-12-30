using Microsoft.Playwright;
using Modules.Restaurant.Kitchen;

namespace App.Screens.Tests;

/// <summary>What the tables tell without opening them.</summary>
[Trait("Speed", "Slow")]
public sealed class TablesScreenTests(Browser browser)
{
    [Fact]
    public async Task Staff_see_how_many_tables_are_free_and_can_show_only_their_own()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var (sana, hamza) = (await node.AddAsync("Sana", RestaurantNode.StaffPin, 390, 844), await node.AddAsync("Hamza", RestaurantNode.StaffPin));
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
        await Assertions.Expect(sana.TableCard("3")).ToContainTextAsync("Sana");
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
        await Assertions.Expect(waiter.TableCard("3")).ToContainTextAsync("16 min");
        await Assertions.Expect(waiter.TableCard("3").Locator(".sign")).ToHaveCountAsync(0);
        await Assertions.Expect(waiter.TableCard("8").Locator(".sign")).ToHaveTextAsync("Cooking");

        Task ShowsAsync(string words) => Assertions.Expect(waiter.TableCard("3").Locator(".sign")).ToHaveTextAsync(words);

        async Task FinishAsync(Place place, bool isDone) => await node.Node.Counter.SendAsync(new FinishKitchenTicket(
            (await node.Node.Counter.AskAsync(new ListKitchenTickets(place.PlaceId))).First(k => k.DoneAt is null == isDone).Number, isDone));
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
