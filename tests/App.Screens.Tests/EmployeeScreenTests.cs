using Engine.Contracts.Security;
using Microsoft.Playwright;

namespace App.Screens.Tests;

[Trait("Speed", "Slow")]
public sealed class EmployeeScreenTests(Browser browser)
{
    [Fact]
    public async Task Tables_bills_and_reports_still_name_someone_who_was_removed()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var counter = await node.AddAsync("Sana", RestaurantNode.StaffPin, station: "2");
        await CashScreenTests.PayInCashAsync(counter, "4", naan: 1);
        await counter.PressTableAsync("5");
        await counter.PressExactlyAsync("Drinks");
        await counter.PressAsync("Mint Margarita");
        await counter.PressAsync("Save order");
        var owner = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin, station: "3");

        await node.Node.Counter.SendAsync(new RemoveStaffMember(node.Node.Staff[StaffRole.Operator]));

        await Assertions.Expect(owner.TableCard("5")).ToContainTextAsync("Sana");
        await owner.GoToAsync("Bills");
        await Assertions.Expect(owner.Page.Locator(".bill")).ToContainTextAsync("Sana");
        await owner.GoToAsync("Reports");
        await owner.PressAsync("Waiters");
        await Assertions.Expect(owner.Page.Locator(".report")).ToContainTextAsync("Sana");
    }
}
