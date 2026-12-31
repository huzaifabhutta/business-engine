using Engine.Contracts.Cash;
using Engine.Contracts.Orders;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Contracts.Settings;
using Microsoft.Playwright;
using Modules.Restaurant.Kitchen;

namespace App.Screens.Tests;

/// <summary>The application of a waiter on a phone.</summary>
[Trait("Speed", "Slow")]
public sealed class WaiterScreenTests(Browser browser)
{
    [Fact]
    public async Task A_waiter_plays_an_evening_on_a_phone_from_the_order_to_the_cash_for_the_cashier()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        await node.OpenKitchensAsync();
        var bilal = await AddWaiterAsync(node, "Bilal");
        await Readable.CheckBothAsync(bilal, "free tables");

        // An order: a tap on a price is one of it, and a wish is one more tap.
        await bilal.PressTableAsync("4");
        await bilal.PressAsync("Chicken Karahi, Full");
        await bilal.PressExactlyAsync("Tandoor");
        await bilal.PressAsync("Roghni Naan");
        await bilal.PressAsync("Roghni Naan, Rs");
        await bilal.PressAsync("Roghni Naan, Rs");
        await bilal.PressExactlyAsync("One less: Roghni Naan");
        await bilal.PictureAsync("waiter-2-menu");
        await Readable.CheckBothAsync(bilal, "menu");
        await bilal.PressAsync("Review items (3)");
        await bilal.PressExactlyAsync("Less spicy");
        await bilal.PictureAsync("waiter-3-review");
        await Readable.CheckBothAsync(bilal, "review");
        await bilal.PressExactlyAsync("Send to kitchen");
        await bilal.SeesAsync("Order sent to the kitchen");
        await Assertions.Expect(Lines(bilal)).ToHaveTextAsync(["1Chicken Karahi, FullLess spicyCooking", "2Roghni NaanCooking"]);

        // They want something to drink.
        await bilal.PressExactlyAsync("Add items");
        await bilal.PressExactlyAsync("Drinks");
        await bilal.PressAsync("Mint Margarita");
        await bilal.PressAsync("Review items (1)");
        await bilal.SeesAsync("No ice");
        await bilal.PressExactlyAsync("Send to kitchen");
        await Assertions.Expect(Lines(bilal)).ToHaveCountAsync(3);
        await bilal.PictureAsync("waiter-4-order");
        await Readable.CheckBothAsync(bilal, "order");

        // More guests come, and the tables are joined.
        await bilal.PressExactlyAsync("Tables");
        await bilal.PressTableAsync("5");
        await bilal.PressExactlyAsync("Use 2 tables");
        await bilal.SeesAsync("Table 4 + 5");
        await bilal.PressExactlyAsync("Back");

        // Food is ready, and somebody brings it.
        await FinishAsync(node, 0);
        await bilal.SeesAsync("Table 4 + 5 is ready to serve");
        await bilal.PictureAsync("waiter-1-tables");
        await Readable.CheckBothAsync(bilal, "tables");
        await bilal.PressExactlyAsync("Mark served");
        await Assertions.Expect(bilal.Page.Locator(".ready-bar")).ToHaveCountAsync(0);
        await bilal.PressTableAsync("4 + 5");
        await Assertions.Expect(Lines(bilal)).ToHaveTextAsync(["1Chicken Karahi, FullLess spicyServed", "2Roghni NaanServed", "1Mint MargaritaCooking"]);

        // 1,800 + 180 + 280 with 16 % tax.
        await bilal.PressExactlyAsync("Bill");
        await Assertions.Expect(bilal.Page.Locator(".hand-totals strong")).ToHaveTextAsync(["Rs 2,621.60", "Rs 2,440.80"]);
        await bilal.PictureAsync("waiter-5-bill");
        await Readable.CheckBothAsync(bilal, "bill");
        await bilal.PressAsync("Cash");
        await Assertions.Expect(Record(bilal)).ToBeDisabledAsync();
        await bilal.PressExactlyAsync("+ Rs 1,000");
        await bilal.SeesAsync("Remaining");
        await bilal.PressExactlyAsync("+ Rs 1,000");
        await bilal.PressExactlyAsync("+ Rs 1,000");
        await Assertions.Expect(bilal.Page.Locator(".hand-change")).ToContainTextAsync("Rs 378.40");
        await bilal.PictureAsync("waiter-6-cash");
        await Readable.CheckAsync(bilal, "cash");
        await Record(bilal).ClickAsync();
        await Assertions.Expect(bilal.Page.Locator(".change")).ToContainTextAsync("Rs 378.40");
        await bilal.PictureAsync("waiter-7-receipt");
        await bilal.PressExactlyAsync("Done");

        // Their drink is still being made, so they sit there although everything is paid.
        await Assertions.Expect(bilal.TableCard("4 + 5")).ToContainTextAsync("Paid · Cooking");
        foreach (var ticket in await node.Node.Counter.AskAsync(new ListUnservedTickets())) await node.Node.Counter.SendAsync(new FinishKitchenTicket(ticket.Number, true));
        await bilal.SeesAsync("Table 4 + 5 is ready to serve");
        await bilal.PictureAsync("waiter-7-paid");
        await Readable.CheckBothAsync(bilal, "paid tables");
        await bilal.PressExactlyAsync("Mark served");
        await Assertions.Expect(bilal.TableCard("4 + 5")).ToHaveTextAsync("4 + 5Paid");
        await bilal.PressTableAsync("4 + 5");
        await bilal.PressExactlyAsync("Free table");
        await Assertions.Expect(bilal.TableCard("4")).ToContainTextAsync("4 seats");

        // The next guests pay by card, which is no cash that somebody holds.
        await bilal.PressTableAsync("1");
        await bilal.PressExactlyAsync("Tandoor");
        await bilal.PressAsync("Roghni Naan");
        await bilal.PressAsync("Review items (1)");
        await bilal.PressExactlyAsync("Send to kitchen");
        await bilal.PressExactlyAsync("Bill");
        await bilal.PressAsync("Card or digital");
        await bilal.FillAsync("Last 4 digits of the approval code", "4821");
        await bilal.PictureAsync("waiter-8-card");
        await Readable.CheckAsync(bilal, "card");
        await bilal.PressExactlyAsync("Record payment");
        await bilal.PressExactlyAsync("Done");
        var sales = await node.Node.Counter.AskAsync(new ListSales(null));
        Assert.Equal([97.20m, 2_621.60m], sales.Select(s => s.Total));

        await bilal.GoToAsync("Cash held");
        await Assertions.Expect(bilal.Page.Locator(".hand-change")).ToContainTextAsync("Rs 2,621.60");
        await Assertions.Expect(Lines(bilal)).ToHaveCountAsync(1);
        await Assertions.Expect(Lines(bilal)).ToContainTextAsync("4 + 5");
        await bilal.PictureAsync("waiter-9-held");
        await Readable.CheckBothAsync(bilal, "cash held");
        await bilal.PressExactlyAsync("Hand over to cashier");
        await bilal.SeesAsync("Waiting for the cashier to confirm.");
        var held = Assert.Single((await node.Node.Counter.AskAsync(new ReadOpenDay())).Held);
        Assert.Equal(("Bilal", 2_621.60m, true), (held.Name, held.Amount, held.OfferedAt is not null));
        await node.Node.Counter.SendAsync(new ReceiveCash(held.UserId, held.Amount, held.Amount));
        await bilal.SeesAsync("You hold no cash.");
    }

    [Fact]
    public async Task New_guests_get_two_tables_and_no_message_covers_a_button()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var bilal = await AddWaiterAsync(node, "Bilal");
        await bilal.GoToAsync("Join tables");
        await bilal.PressTableAsync("4");
        await bilal.PressTableAsync("3");
        await bilal.PictureAsync("waiter-join");
        await Readable.CheckBothAsync(bilal, "join tables");

        // Another language begins the page again.
        await bilal.PressTableAsync("4");
        await bilal.PressTableAsync("3");
        await bilal.PressExactlyAsync("Use 2 tables");
        await bilal.PressExactlyAsync("Tandoor");
        await bilal.PressAsync("Roghni Naan");
        await bilal.PressAsync("Review items (1)");
        await bilal.PressExactlyAsync("Save order");
        await bilal.SeesAsync("Table 3 + 4");
        await bilal.SeesAsync("Order saved");
        await OrderEaseTests.CheckMessageAsync(bilal);
        Assert.Single(await node.Node.Counter.AskAsync(new ListOpenOrders()));
    }

    [Fact]
    public async Task Every_waiter_sees_their_own_tables_first_and_those_of_the_others_below()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        await node.OpenKitchensAsync();
        var (bilal, kiran) = (await AddWaiterAsync(node, "Bilal"), await AddWaiterAsync(node, "Kiran"));
        await SendNaanAsync(bilal, "2");
        await SendNaanAsync(kiran, "7");
        await Assertions.Expect(bilal.Page.Locator(".my-table:not(.other)")).ToHaveCountAsync(1);
        await Assertions.Expect(bilal.TableCard("7")).ToContainTextAsync("Kiran");

        // Only the waiter of the table is told that the food is ready.
        await FinishAsync(node, 0);
        await bilal.SeesAsync("Table 2 is ready to serve");
        Assert.Equal(1, await bilal.Page.Locator(".ready-bar").CountAsync());

        // An order that was begun and not sent waits among the own tables.
        await bilal.PressTableAsync("3");
        await bilal.PressAsync("Roghni Naan");
        await bilal.PressExactlyAsync("Back");
        await Assertions.Expect(bilal.TableCard("3")).ToContainTextAsync("Not saved");
        await bilal.Page.ReloadAsync();
        await bilal.PressTableAsync("3");
        await bilal.SeesAsync("Roghni Naan");
    }

    [Fact]
    public async Task What_the_kitchen_started_is_only_taken_off_with_a_reason_and_a_manager()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        await node.OpenKitchensAsync();
        var bilal = await AddWaiterAsync(node, "Bilal");
        await SendNaanAsync(bilal, "2");
        await bilal.PressTableAsync("2");
        await bilal.PressAsync("Roghni Naan");
        await bilal.PressExactlyAsync("One more");
        await bilal.PressExactlyAsync("Edit");
        await bilal.PressExactlyAsync("Send order");
        await Assertions.Expect(Lines(bilal)).ToHaveTextAsync("2Roghni NaanCooking");

        await bilal.PressExactlyAsync("Cancel order");
        await bilal.FillAsync("Reason for cancellation", "Guests left");
        await bilal.Page.Locator("dialog button.danger").ClickAsync();
        await bilal.SeesAsync("Already sent to the kitchen");
        await bilal.FillAsync("PIN", RestaurantNode.StaffPin);
        await bilal.PressExactlyAsync("Void item");
        await bilal.SeesAsync("Order cancelled");
        Assert.Empty(await node.Node.Counter.AskAsync(new ListOpenOrders()));
    }

    [Fact]
    public async Task Guests_pay_apart_and_the_invoice_can_come_before_the_money()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var bilal = await AddWaiterAsync(node, "Bilal");
        await bilal.PressTableAsync("2");
        await bilal.PressExactlyAsync("Tandoor");
        await bilal.PressAsync("Roghni Naan, Rs");
        await bilal.PressAsync("Roghni Naan, Rs");
        await bilal.PressAsync("Review items (2)");
        await bilal.PressExactlyAsync("Save order");
        await bilal.PressExactlyAsync("Bill");
        await bilal.PressAsync("Split by item");
        await bilal.PressExactlyAsync("One more: Roghni Naan");
        await bilal.SeesAsync("Rs 104.40");
        await Readable.CheckAsync(bilal, "split");
        await bilal.PictureAsync("waiter-split");
        await bilal.PressExactlyAsync("Pay for selection");
        await bilal.PressAsync("Cash");
        await bilal.PressExactlyAsync("Exact amount");
        await Record(bilal).ClickAsync();
        await bilal.PressExactlyAsync("Next guest");

        await bilal.PressAsync("Cash");
        await bilal.PressExactlyAsync("Print invoice");
        await bilal.PressExactlyAsync("Done");
        await Assertions.Expect(bilal.TableCard("2")).ToContainTextAsync("To pay");
        await bilal.PressTableAsync("2");
        await bilal.SeesAsync("Awaiting payment");
        await bilal.PressAsync("Cash");
        await bilal.PressExactlyAsync("Exact amount");
        await Record(bilal).ClickAsync();
        await bilal.PressExactlyAsync("Done");
        await Assertions.Expect(bilal.TableCard("2")).ToContainTextAsync("seats");
        Assert.Equal([104.40m, 104.40m], (await node.Node.Counter.AskAsync(new ListSales(null))).Select(s => s.Total));
    }

    [Fact]
    public async Task A_payment_whose_answer_got_lost_is_not_taken_twice()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var bilal = await AddWaiterAsync(node, "Bilal");
        await SendNaanAsync(bilal, "2", "Save order");
        await bilal.PressTableAsync("2");
        await bilal.PressExactlyAsync("Bill");
        await bilal.PressAsync("Cash");
        await bilal.PressExactlyAsync("+ Rs 500");
        await bilal.Page.RouteAsync("**/CompleteSale", async route =>
        {
            await route.FetchAsync();
            await route.AbortAsync();
        });
        await Record(bilal).ClickAsync();
        await Assertions.Expect(bilal.Page.Locator(".change")).ToContainTextAsync("Rs 395.60");
        Assert.Single(await node.Node.Counter.AskAsync(new ListSales(null)));
    }

    [Fact]
    public async Task Without_payments_away_from_the_counter_a_phone_only_reads_out_the_bill()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        await node.Node.Counter.SendAsync(new SwitchPart("collecting", false));
        var bilal = await AddWaiterAsync(node, "Bilal");
        await SendNaanAsync(bilal, "2", "Save order");
        await bilal.PressTableAsync("2");
        await bilal.PressExactlyAsync("Bill");
        await bilal.SeesAsync("Payments are taken at the counter.");
        await Assertions.Expect(bilal.Page.Locator(".hand-totals button")).ToHaveCountAsync(0);
        await Assertions.Expect(bilal.Page.Locator("header nav a", new() { HasText = "Cash held" })).ToHaveCountAsync(0);
    }

    private static ILocator Lines(Tablet phone) => phone.Page.Locator(".hand-lines li");

    private static ILocator Record(Tablet phone) => phone.Page.GetByRole(AriaRole.Button, new() { Name = "Record cash payment" });

    private static async Task<Tablet> AddWaiterAsync(RestaurantNode node, string name)
    {
        var person = Guid.NewGuid();
        await node.Node.Counter.SendAsync(new SaveStaffMember(person, name, StaffRole.Assistant));
        await node.Node.Counter.SendAsync(new SetPin(person, new SecretText(RestaurantNode.StaffPin)));
        return await node.AddAsync(name, RestaurantNode.StaffPin, 390, 844);
    }

    private static async Task SendNaanAsync(Tablet waiter, string table, string send = "Send to kitchen")
    {
        await waiter.PressTableAsync(table);
        await waiter.PressExactlyAsync("Tandoor");
        await waiter.PressAsync("Roghni Naan");
        await waiter.PressAsync("Review items (1)");
        await waiter.PressExactlyAsync(send);
        await waiter.SeesAsync("Ordered");
        await waiter.PressExactlyAsync("Back");
    }

    /// <summary>Marks the oldest ticket of a station as finished.</summary>
    private static async Task FinishAsync(RestaurantNode node, int station)
    {
        var place = (await node.Node.Counter.AskAsync(new ListPlaces()))[station];
        await node.Node.Counter.SendAsync(new FinishKitchenTicket((await node.Node.Counter.AskAsync(new ListKitchenTickets(place.PlaceId)))[0].Number, true));
    }
}
