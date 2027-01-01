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
    public async Task A_page_that_could_not_be_loaded_says_so_and_opens_by_itself_when_the_connection_is_back()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var owner = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin);
        await owner.Page.RouteAsync("**/react/settings.js", route => route.AbortAsync());
        await owner.GoToAsync("Settings");
        await Assertions.Expect(owner.Page.Locator("#messages")).ToContainTextAsync("No connection");
        await owner.Page.UnrouteAllAsync();

        // Nobody has to press anything or load the page again.
        await owner.SeesAsync("Printers");
        await Assertions.Expect(owner.Page.Locator("#messages")).ToBeEmptyAsync();
    }

    [Fact]
    public async Task An_order_that_is_still_empty_stays_open_in_another_language()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var waiter = await node.AddAsync("Sana", RestaurantNode.StaffPin);
        await waiter.PressTableAsync("4");
        await waiter.SeesAsync("Table 4");
        var address = waiter.Page.Url;
        await waiter.PressExactlyAsync("اردو");
        await waiter.SeesAsync("میز 4");
        Assert.Equal(address, waiter.Page.Url);
        await waiter.PressExactlyAsync("English");
        await waiter.PressExactlyAsync("Tandoor");
        await waiter.PressAsync("Roghni Naan");
        await Assertions.Expect(waiter.Page.Locator(".basket .total strong")).ToHaveTextAsync("Rs 90");
    }

    [Theory]
    [InlineData("/waiter")]
    [InlineData("/kitchen")]
    public async Task Nothing_of_the_old_page_goes_on_after_the_language_changed(string application)
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        await node.OpenKitchensAsync();
        var tablet = await node.AddAsync("Sana", RestaurantNode.StaffPin);
        await tablet.Page.AddInitScriptAsync("""
            const running = new Set(), [begin, end] = [setInterval, clearInterval];
            window.setInterval = (...all) => { const timer = begin(...all); running.add(timer); return timer; };
            window.clearInterval = timer => { running.delete(timer); end(timer); };
            window.countTimers = () => running.size;
            """);
        await tablet.Page.GotoAsync($"{node.Node.Node.Address.GetLeftPart(UriPartial.Authority)}{application}");
        var page = tablet.Page.Locator(application == "/waiter" ? ".floor-head" : ".kitchen-top");
        await Assertions.Expect(page).ToBeVisibleAsync();
        var before = await tablet.Page.EvaluateAsync<int>("countTimers()");
        Assert.True(before > 0);
        foreach (var language in new[] { "ur", "en", "ur" })
        {
            if (application == "/kitchen") await tablet.OpenKitchenMenuAsync();
            await tablet.Page.Locator("button.language").ClickAsync();
            await Assertions.Expect(tablet.Page.Locator("html")).ToHaveAttributeAsync("lang", language);
            var (place, english, urdu) = application == "/kitchen" ? (".kitchen-top button", "Menu", "مینو") : ("header .leave", "Sign out", "سائن آؤٹ");
            await Assertions.Expect(tablet.Page.Locator(place)).ToHaveTextAsync(language == "ur" ? urdu : english);
            await Assertions.Expect(page).ToBeVisibleAsync();
        }

        await tablet.Page.WaitForFunctionAsync("before => countTimers() === before", before, new() { Timeout = 5000 });
    }

    [Fact]
    public async Task An_application_that_could_not_be_loaded_begins_by_itself_when_the_connection_is_back()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var waiter = await node.AddAsync("Sana", RestaurantNode.StaffPin);
        await waiter.Page.RouteAsync("**/businesses/restaurant/workplace.js", route => route.AbortAsync());
        await waiter.Page.ReloadAsync();
        await Assertions.Expect(waiter.Page.Locator("#messages")).ToContainTextAsync("No connection");
        await waiter.Page.UnrouteAllAsync();
        await Assertions.Expect(waiter.Page.Locator(".table").First).ToBeVisibleAsync(new() { Timeout = 10_000 });
    }

    /// <summary>Nobody stands in front of a kitchen display to load its page again.</summary>
    [Theory]
    [InlineData("**/apps/staff/main.js")]
    [InlineData("**/shared/api.js")]
    [InlineData("**/shared/style.css")]
    public async Task A_first_page_with_a_missing_file_loads_itself_again_as_soon_as_the_main_computer_answers(string missing)
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var waiter = await node.AddAsync("Sana", RestaurantNode.StaffPin);
        var (isAway, asked) = (true, 0);
        await waiter.Page.RouteAsync(missing, route => isAway ? route.AbortAsync() : route.ContinueAsync());
        var page = new Uri(waiter.Page.Url).AbsolutePath;
        await waiter.Page.RouteAsync(url => new Uri(url).AbsolutePath == page, async route =>
        {
            // The page itself came. After that, the computer is gone for a while.
            if (++asked is 2 or 3) await route.AbortAsync();
            else await route.ContinueAsync();
        });
        await waiter.Page.ReloadAsync(new() { WaitUntil = WaitUntilState.Commit });
        await waiter.Page.WaitForTimeoutAsync(3_500);
        isAway = false;

        // One question whether it is there again, and then the page itself. Without its style, the old page shows the same words.
        for (var end = DateTime.UtcNow.AddSeconds(10); asked < 5 && DateTime.UtcNow < end;) await waiter.Page.WaitForTimeoutAsync(100);
        await Assertions.Expect(waiter.Page.Locator(".table").First).ToBeVisibleAsync(new() { Timeout = 10_000 });
        Assert.Equal(5, asked);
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
