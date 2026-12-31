using App.Shipped;
using App.Site.Tests;
using Engine.Contracts.Security;
using Microsoft.Playwright;

namespace App.Screens.Tests;

[Trait("Speed", "Slow")]
public sealed class EmployeeScreenTests(Browser browser)
{
    [Theory]
    [InlineData(390, 844, "en")]
    [InlineData(820, 1180, "ur")]
    [InlineData(1280, 800, "en")]
    public async Task A_new_employee_signs_in_at_once_on_a_tablet_that_waits_and_is_signed_out_when_removed(int width, int height, string language)
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var tablet = await node.AddAsync("Sana", RestaurantNode.StaffPin);
        await tablet.PressAsync("Sign out");
        await tablet.SeesAsync("Select your account");
        var owner = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin, width, height);
        await owner.OpenSetupAsync("Employees");
        await owner.PressAsync("Add employee");
        await owner.FillAsync("Name", "sana");
        await owner.Page.Locator("dialog").GetByLabel("PIN").FillAsync("5512");
        await owner.PressExactlyAsync("Save");
        await owner.SeesAsync("Another employee already has this name.");
        await owner.FillAsync("Name", "Danish");
        await owner.ChooseAsync("Manager");
        await owner.PictureAsync($"employees-add-{width}");
        await Readable.CheckAsync(owner, "add employee");
        await owner.PressExactlyAsync("Save");
        var row = owner.Page.Locator(".employee", new() { HasText = "Danish" });
        await Assertions.Expect(row).ToContainTextAsync("Manager");
        if (language == "ur") await owner.PressAsync("اردو");
        await Assertions.Expect(row).ToBeVisibleAsync();
        await owner.PictureAsync($"employees-list-{width}");
        await Readable.CheckAsync(owner, "employees");
        Assert.True(await owner.Page.EvaluateAsync<bool>("document.documentElement.scrollWidth <= innerWidth"));
        if (language == "ur") await owner.PressAsync("English");

        // The tablet was not touched meanwhile.
        await tablet.SignInAsync("Danish", "5512");
        await tablet.GoToAsync("Settings");
        await Assertions.Expect(tablet.Page.Locator(".tabs a")).ToHaveCountAsync(0);

        // Another role shows other pages, so it begins with signing in again.
        await owner.PressAsync("Edit: Danish");
        await owner.ChooseAsync("Cashier");
        await owner.PressExactlyAsync("Save");
        await Assertions.Expect(row).ToContainTextAsync("Cashier");
        await tablet.SeesAsync("Select your account");
        await owner.PressAsync("New PIN: Danish");
        await owner.Page.Locator("dialog").GetByLabel("New PIN").FillAsync("9034");
        await owner.PressExactlyAsync("Save");
        await owner.SeesAsync("Saved");
        await tablet.SignInAsync("Danish", "9034");
        await Assertions.Expect(tablet.Page.Locator("header nav a", new() { HasText = "Settings" })).ToHaveCountAsync(0);

        // A technician works only at the main computer, so no tablet offers the name.
        await tablet.PressAsync("Sign out");
        await owner.PressAsync("Edit: Danish");
        await owner.ChooseAsync("Technician");
        await owner.PressExactlyAsync("Save");
        await Assertions.Expect(row).ToContainTextAsync("Technician");
        await tablet.SeesAsync("Select your account");
        await Assertions.Expect(tablet.Page.GetByRole(AriaRole.Button, new() { Name = "Danish" })).ToHaveCountAsync(0);

        await owner.PressAsync("Edit: Danish");
        await owner.PressExactlyAsync("Remove employee");
        await owner.PressExactlyAsync("Remove employee");
        await Assertions.Expect(row).ToHaveCountAsync(0);
        await tablet.SeesAsync("Select your account");
        await Assertions.Expect(tablet.Page.GetByRole(AriaRole.Button, new() { Name = "Danish" })).ToHaveCountAsync(0);
    }

    [Theory]
    [InlineData(390, 844)]
    [InlineData(1280, 800)]
    public async Task An_owner_sees_each_permission_and_changes_it_for_one_person(int width, int height)
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var owner = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin, width, height);
        await owner.OpenSetupAsync("Employees");
        var row = owner.Page.Locator(".employee", new() { HasText = "Sana" });
        await Assertions.Expect(row).Not.ToContainTextAsync("Changed permissions");

        await owner.PressAsync("Permissions: Sana");
        var sheet = owner.Page.Locator("dialog");
        await Assertions.Expect(sheet.GetByLabel("Take payments and manage the cash drawer")).ToBeCheckedAsync();
        await Assertions.Expect(sheet.GetByLabel("Refund sales")).Not.ToBeCheckedAsync();
        await sheet.GetByLabel("Refund sales").CheckAsync();
        await sheet.GetByLabel("Take payments and manage the cash drawer").UncheckAsync();
        await owner.PressExactlyAsync("Save");
        await Assertions.Expect(row).ToContainTextAsync("Changed permissions: 2");
        await owner.PictureAsync($"permissions-list-{width}");
        await Readable.CheckBothAsync(owner, "employees with permissions");

        await owner.PressAsync("Permissions: Sana");
        await owner.SeesAsync("Added to the role Cashier");
        await owner.SeesAsync("Removed from the role Cashier");
        await owner.PictureAsync($"permissions-{width}");
        await Readable.CheckAsync(owner, "permissions of one person");
        Assert.True(await owner.Page.EvaluateAsync<bool>("document.documentElement.scrollWidth <= innerWidth"));

        await owner.PressAsync("Restore the role Cashier");
        await Assertions.Expect(row).Not.ToContainTextAsync("Changed permissions");

        // Nobody changes what an owner may do.
        await Assertions.Expect(owner.Page.GetByRole(AriaRole.Button, new() { Name = "Permissions: Ayesha" })).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task Every_permission_that_can_be_given_has_words()
    {
        await using var node = await TestNode.OpenAsync([.. ShippedModules.All]);
        var names = (await node.Counter.AskAsync(new ReadPermissions())).Select(p => p.Name).ToArray();
        Assert.Contains("selfordering.manage-codes", names);

        // Nothing on a menu is counted in stock yet, so there is no page for it either.
        Assert.Equal(["stock.change"], names.Where(n => !PageFiles.Words.Contains($"permission.{n}")));
    }

    [Fact]
    public async Task An_owner_cannot_remove_themselves_or_give_away_their_own_role()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var owner = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin);
        await owner.OpenSetupAsync("Employees");
        await owner.PressAsync("Edit: Ayesha");
        await Assertions.Expect(owner.Page.GetByRole(AriaRole.Radio, new() { Name = "Manager" })).ToBeDisabledAsync();
        await Assertions.Expect(owner.Page.GetByRole(AriaRole.Button, new() { Name = "Remove employee" })).ToHaveCountAsync(0);
    }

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

        await owner.TableSaysAsync("5", "Sana");
        await owner.GoToAsync("Orders");
        await Assertions.Expect(owner.Page.Locator(".bill")).ToContainTextAsync("Sana");
        await owner.OpenReportAsync("Waiter sales");
        await Assertions.Expect(owner.Page.Locator(".report")).ToContainTextAsync("Sana");
    }
}
