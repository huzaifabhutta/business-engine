using Engine.Contracts.Orders;
using Engine.Contracts.Security;
using Engine.Contracts.Settings;
using Microsoft.Playwright;

namespace App.Screens.Tests;

/// <summary>The pages show what a person may do, whatever their role is called.</summary>
[Trait("Speed", "Slow")]
public sealed class RoleScreenTests(Browser browser)
{
    [Fact]
    public async Task A_waiter_takes_an_order_and_sees_neither_the_drawer_nor_a_way_to_take_money()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        await AddPersonAsync(node, "Adeel", StaffRole.Assistant);

        // Even at a counter, a waiter has the application of the waiters.
        var tablet = await node.AddAsync("Adeel", RestaurantNode.StaffPin, station: "2");
        await tablet.Page.WaitForURLAsync("**/waiter**");
        await tablet.PressTableAsync("4");
        await tablet.PressExactlyAsync("Tandoor");
        await tablet.PressAsync("Naan Rs 40");
        await tablet.PressAsync("Save order");
        await tablet.PressExactlyAsync("Back");
        await tablet.TableSaysAsync("4", "Adeel");
        await Assertions.Expect(tablet.Page.Locator("header nav a", new() { HasText = "Orders" })).ToHaveCountAsync(0);
        await Assertions.Expect(tablet.Page.Locator("header nav a", new() { HasText = "Cash drawer" })).ToHaveCountAsync(0);
        await tablet.PictureAsync("role-waiter");

        var order = Assert.Single(await node.Node.Counter.AskAsync(new ListOpenOrders()));
        await tablet.Page.GotoAsync($"/waiter#/pay/{order.Content.OrderId}");
        await tablet.SeesAsync("Payments are taken at the counter.");
        await Assertions.Expect(tablet.Page.GetByRole(AriaRole.Button, new() { Name = "Print invoice" })).ToHaveCountAsync(0);
        await tablet.PictureAsync("role-waiter-pay");

        // Typing the address of the counter or of the office leads back.
        foreach (var address in new[] { "/pos", "/office" })
        {
            await tablet.Page.GotoAsync(address);
            await tablet.Page.WaitForURLAsync("**/waiter**");
        }
    }

    [Fact]
    public async Task Whoever_cooks_sees_the_kitchen_and_nothing_else()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        await node.OpenKitchensAsync();
        await AddPersonAsync(node, "Nasir", StaffRole.Preparer);
        var tablet = await node.AddAsync("Nasir", RestaurantNode.StaffPin);
        await tablet.Page.WaitForURLAsync("**/kitchen**");
        await tablet.SeesAsync("All stations");
        await tablet.OpenKitchenMenuAsync();
        await tablet.SeesAsync("Sign out");
        await Assertions.Expect(tablet.Page.Locator(".applications")).ToHaveCountAsync(0);
        await tablet.PictureAsync("role-kitchen");
        await tablet.Page.GotoAsync("/waiter");
        await tablet.Page.WaitForURLAsync("**/kitchen**");
    }

    [Fact]
    public async Task A_permission_that_is_given_or_taken_away_changes_the_open_pages_at_once()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var counter = await node.AddAsync("Sana", RestaurantNode.StaffPin, station: "2");
        await Assertions.Expect(counter.Page.Locator("header .applications")).ToHaveCountAsync(1);
        await counter.Page.Locator("header .applications").ClickAsync();
        await Assertions.Expect(counter.Page.Locator("dialog a", new() { HasText = "Back Office" })).ToHaveCountAsync(0);
        await counter.Page.Keyboard.PressAsync("Escape");

        var sana = node.Node.Staff[StaffRole.Operator];
        await node.Node.Counter.SendAsync(new ChangePermissions(sana, ["orders.take", "sales.sell", "reports.view"]));
        await Assertions.Expect(counter.Page.Locator("header .who")).ToContainTextAsync("Sana");
        await counter.OpenReportAsync("Sales summary");
        await Assertions.Expect(counter.Page.Locator("header nav a", new() { HasText = "Settings" })).ToHaveCountAsync(0);
        await counter.PictureAsync("role-reports");

        // There is no kitchen display to go to either.
        await node.Node.Counter.SendAsync(new SwitchPart("restaurant.display", false));
        await node.Node.Counter.SendAsync(new ChangePermissions(sana, []));
        await counter.SeesAsync("Your role has no application on this device.");
        await counter.PictureAsync("role-nothing");
        await Readable.CheckAsync(counter, "nothing to do");
    }

    [Fact]
    public async Task A_refund_is_approved_by_whoever_has_the_permission_and_not_by_the_role()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var nadia = await AddPersonAsync(node, "Nadia", StaffRole.Operator);
        await node.Node.Counter.SendAsync(new ChangePermissions(nadia, ["orders.take", "sales.sell", "sales.return"]));
        await node.Node.Counter.SendAsync(new ChangePermissions(node.Node.Staff[StaffRole.Manager], ["orders.take", "sales.sell", "reports.view"]));
        var counter = await node.AddAsync("Sana", RestaurantNode.StaffPin, station: "2");
        await CashScreenTests.PayInCashAsync(counter, "4", naan: 1);
        await counter.GoToAsync("Orders");
        await counter.PressAsync("LHR-2-000001");
        await counter.PressExactlyAsync("Select items to refund");
        await counter.Page.Locator(".split li").First.GetByRole(AriaRole.Button, new() { Name = "One more" }).ClickAsync();
        await counter.FillAsync("Reason", "Cold");
        await counter.PressExactlyAsync("Refund payment");
        await counter.SeesAsync("Approved by");
        await Assertions.Expect(counter.Page.GetByLabel("Approved by").Locator("option")).ToHaveTextAsync(["Nadia", "Ayesha"]);
        await counter.PictureAsync("role-approval");
    }

    private static async Task<Guid> AddPersonAsync(RestaurantNode node, string name, StaffRole role)
    {
        var person = Guid.NewGuid();
        await node.Node.Counter.SendAsync(new SaveStaffMember(person, name, role));
        await node.Node.Counter.SendAsync(new SetPin(person, new SecretText(RestaurantNode.StaffPin)));
        return person;
    }
}
