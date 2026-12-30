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

        // Both are measured in one step. Between two steps, the page may draw them again.
        await tablet.TableCard("2").WaitForAsync();
        Assert.True(await tablet.Page.EvaluateAsync<bool>("""
            () => {
              const [first, second] = ["1", "2"].map(name => document.querySelector(`[data-table='${name}']`).getBoundingClientRect());
              return first.y === second.y && second.x > first.x;
            }
            """));

        await tablet.PressTableAsync("4");
        await tablet.PressAsync("Chicken Karahi");
        await tablet.ChooseAsync("Full");
        await tablet.ChooseAsync("Boneless");
        await tablet.FillAsync("Note for the kitchen", "Less spicy");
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
        await tablet.PressAsync("Move or merge");
        await tablet.PressTableAsync("7");
        await tablet.PressTableAsync("4");
        await tablet.PictureAsync($"{device}-4-move");
        await tablet.PressExactlyAsync("Use table 7");
        await tablet.SeesAsync("Table 7");
        await tablet.PressExactlyAsync("Back");
        await tablet.TableSaysAsync("7", "Rs 2,220.50");
        await tablet.TableSaysAsync("4", "Free");

        await tablet.PressTableAsync("2");
        await tablet.PressExactlyAsync("Drinks");
        await tablet.PressAsync("Mint Margarita");
        await tablet.PressAsync("Save order");
        await tablet.SeesAsync("Order saved");
        await tablet.PressAsync("Move or merge");
        await tablet.PressTableAsync("7");
        await tablet.SeesAsync("Table 7 has an open order");
        await tablet.PressTableAsync("2");
        await tablet.PressExactlyAsync("Use table 7");
        await Assertions.Expect(tablet.Lines).ToHaveCountAsync(4);
        await tablet.SeesAsync("Table 7");
        await tablet.PictureAsync($"{device}-5-joined");
        await tablet.PressExactlyAsync("Back");
        await tablet.TableSaysAsync("7", "Rs 2,500.50");
        await tablet.PictureAsync($"{device}-6-tables-taken");

        var open = Assert.Single(await node.Node.Counter.AskAsync(new ListOpenOrders()));
        Assert.Equal(
            ["Mint Margarita 1 280", "Chicken Karahi, Full, Boneless 1 2050.5", "Naan 2 40", "Roghni Naan 1 90"],
            open.Content.Lines.Select(l => FormattableString.Invariant($"{l.Name} {l.Quantity:0.###} {l.UnitPrice:0.##}")));
        Assert.Equal("Less spicy", open.Content.Lines[1].Attributes!["note"]);
    }

    [Fact]
    public async Task An_order_that_is_still_empty_stays_open_when_the_browser_reports_its_address_twice()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var tablet = await node.AddAsync("Sana", RestaurantNode.StaffPin);
        await tablet.PressTableAsync("1");
        await Assertions.Expect(tablet.Page.GetByPlaceholder("Search the menu")).ToBeVisibleAsync();

        // It does so when someone taps a table in the moment in which the language changes.
        await tablet.Page.EvaluateAsync("window.dispatchEvent(new HashChangeEvent('hashchange'))");
        await tablet.Page.WaitForTimeoutAsync(300);
        await Assertions.Expect(tablet.Page.GetByPlaceholder("Search the menu")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Takeaway_and_phone_orders_are_taken_with_a_name_a_number_and_an_address()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var tablet = await node.AddAsync("Sana", RestaurantNode.StaffPin);
        await tablet.GoToAsync("Takeaway and phone");
        await tablet.PressAsync("New takeaway");
        await tablet.FillAsync("Customer name", "Ahmed");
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
        await tablet.PressExactlyAsync("Edit");
        await tablet.Lines.Nth(1).ClickAsync();
        await tablet.PressExactlyAsync("Remove");
        await tablet.PressAsync("Save order");
        await Assertions.Expect(tablet.Page.Locator(".lines .new")).ToHaveCountAsync(0);
        Assert.Equal((3m, 1), await ReadAsync());

        await tablet.PressAsync("Cancel order");
        await tablet.FillAsync("Reason for cancellation", "Guests left");
        await tablet.Page.Locator("dialog button.danger").ClickAsync();
        await tablet.SeesAsync("Order cancelled");
        await tablet.TableSaysAsync("5", "Free");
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
        await Assertions.Expect(tablet.Page.Locator("nav [aria-current]")).ToHaveTextAsync("Takeaway and phone");
        await tablet.PressExactlyAsync("Back");
    }
}
