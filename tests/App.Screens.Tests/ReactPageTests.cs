using Microsoft.Playwright;

namespace App.Screens.Tests;

/// <summary>Pages with React live in the same frame as those without it.</summary>
[Trait("Speed", "Slow")]
public sealed class ReactPageTests(Browser browser)
{
    [Fact]
    public async Task A_page_that_is_closed_leaves_nothing_open_and_asks_for_nothing_any_more()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var owner = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin);
        await owner.OpenSetupAsync("Devices");
        await owner.PressAsync("Add printer");
        await Assertions.Expect(owner.Page.Locator("dialog[open]")).ToBeVisibleAsync();

        // The page asks for the devices every five seconds while it is open.
        await owner.Page.EvaluateAsync("location.hash = '#/staff'");
        await Assertions.Expect(owner.Page.Locator(".employee").First).ToBeVisibleAsync();
        await Assertions.Expect(owner.Page.Locator("dialog")).ToHaveCountAsync(0);
        var asked = 0;
        owner.Page.Request += (_, request) => { if (request.Url.EndsWith("/ListDevices", StringComparison.Ordinal)) asked++; };
        await owner.Page.WaitForTimeoutAsync(5500);
        Assert.Equal(0, asked);

        // Another language draws everything again. The old page must be gone then too.
        await owner.OpenSetupAsync("Devices");
        await owner.Page.EvaluateAsync("document.querySelector('button.language').click()");
        await Assertions.Expect(owner.Page.Locator("html")).ToHaveAttributeAsync("lang", "ur");
        await Assertions.Expect(owner.Page.Locator(".printers")).ToHaveCountAsync(1);
        await owner.Page.EvaluateAsync("location.hash = '#/staff'");
        await Assertions.Expect(owner.Page.Locator(".employee").First).ToBeVisibleAsync();
        asked = 0;
        await owner.Page.WaitForTimeoutAsync(5500);
        Assert.Equal(0, asked);
    }

    [Fact]
    public async Task What_a_person_is_typing_stays_when_something_changes_elsewhere()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var owner = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin);
        await owner.OpenSetupAsync("Employees");
        await owner.PressAsync("Add employee");
        await owner.FillAsync("Name", "Dani");
        await owner.ChooseAsync("Manager");
        var other = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin);
        await other.OpenSetupAsync("Employees");
        await other.PressAsync("Add employee");
        await other.FillAsync("Name", "Farah");
        await other.Page.Locator("dialog").GetByLabel("PIN").FillAsync("5512");
        await other.PressExactlyAsync("Save");

        // The list behind the open sheet has the new person, and the sheet is as it was.
        await Assertions.Expect(owner.Page.Locator(".employee", new() { HasText = "Farah" })).ToHaveCountAsync(1);
        await Assertions.Expect(owner.Page.Locator("dialog").GetByLabel("Name")).ToHaveValueAsync("Dani");
        await Assertions.Expect(owner.Page.Locator("dialog input[value=Manager]")).ToBeCheckedAsync();
        await owner.Page.Locator("dialog").GetByLabel("PIN").FillAsync("9034");
        await owner.PressExactlyAsync("Save");
        await Assertions.Expect(owner.Page.Locator(".employee", new() { HasText = "Dani" })).ToHaveCountAsync(1);
        await Assertions.Expect(owner.Page.Locator("dialog")).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task The_name_of_a_new_device_stays_when_the_language_changes()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var tablet = await node.AddUnknownAsync();
        await tablet.FillAsync("Device name", "Roof tablet");
        await tablet.PressExactlyAsync("اردو");
        await tablet.SeesAsync("اس ڈیوائس کو جوڑیں");
        await Assertions.Expect(tablet.Page.Locator("form input")).ToHaveValueAsync("Roof tablet");
        await tablet.PressExactlyAsync("English");
        await tablet.PressAsync("Request approval");
        await tablet.SeesAsync("Waiting for approval");
    }

    [Fact]
    public async Task A_page_that_could_not_be_loaded_says_so_and_opens_when_the_connection_is_back()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var owner = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin);
        await owner.Page.RouteAsync("**/react/settings.js", route => route.AbortAsync());
        await owner.GoToAsync("Settings");
        await Assertions.Expect(owner.Page.Locator("#messages")).ToContainTextAsync("No connection");
        await owner.GoToAsync("Tables");
        await owner.Page.UnrouteAllAsync();
        await owner.GoToAsync("Settings");
        await owner.SeesAsync("Printers");
    }

    [Fact]
    public async Task No_page_asks_another_address_for_anything()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var owner = await node.AddUnknownAsync();
        List<string> addresses = [];
        owner.Page.Request += (_, request) => addresses.Add(new Uri(request.Url).GetLeftPart(UriPartial.Authority));
        await owner.Page.ReloadAsync();
        await node.ConnectAsync(owner, "Ayesha", RestaurantNode.OwnerPin, "2");
        foreach (var page in LookTests.OwnerPages) await owner.GoToAsync(page);
        foreach (var page in new[] { "Business profile", "Employees", "Devices" }) await owner.OpenSetupAsync(page);
        Assert.True(addresses.Count > 50);
        Assert.Equal(node.Node.Node.Address.GetLeftPart(UriPartial.Authority), Assert.Single(addresses.Distinct()));
    }
}
