using Microsoft.Playwright;

namespace App.Screens.Tests;

[Trait("Speed", "Slow")]
public sealed class StartScreenTests(Browser browser)
{
    [Fact]
    public async Task The_next_person_signs_in_while_the_answer_to_signing_out_is_still_on_its_way()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var tablet = await node.AddAsync("Sana", RestaurantNode.StaffPin);
        await Assertions.Expect(tablet.TableCard("1")).ToBeVisibleAsync();
        var answer = new TaskCompletionSource();
        await tablet.Page.RouteAsync("**/SignOut", async route =>
        {
            var real = await route.FetchAsync();
            await answer.Task;
            await route.FulfillAsync(new() { Response = real });
        });

        // The open connection says it first.
        await tablet.PressExactlyAsync("Sign out");
        await tablet.PressAsync("Hamza");
        foreach (var digit in RestaurantNode.StaffPin) await tablet.PressExactlyAsync($"{digit}");
        var late = tablet.Page.WaitForResponseAsync("**/SignOut");
        answer.SetResult();
        await (await late).FinishedAsync();
        await tablet.Page.WaitForTimeoutAsync(300);
        await tablet.PressExactlyAsync("✓");
        await Assertions.Expect(tablet.Page.Locator(".who")).ToContainTextAsync("Hamza");
        await Assertions.Expect(tablet.TableCard("1")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Whoever_changes_the_language_while_the_pages_still_load_keeps_the_order_that_was_begun()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var tablet = await node.AddUnknownAsync();
        var (asked, answer) = (0, new TaskCompletionSource());
        await tablet.Page.RouteAsync("**/restaurant.ListTables", async route =>
        {
            if (Interlocked.Increment(ref asked) == 1) await answer.Task;
            await route.ContinueAsync();
        });
        await node.ConnectAsync(tablet, "Sana", RestaurantNode.StaffPin);
        await tablet.PressExactlyAsync("اردو");
        await tablet.PressTableAsync("4");
        await Assertions.Expect(tablet.Page.Locator(".page-order")).ToBeVisibleAsync();
        var late = tablet.Page.WaitForResponseAsync("**/restaurant.ListTables");
        answer.SetResult();
        await (await late).FinishedAsync();
        await tablet.Page.WaitForTimeoutAsync(300);
        await Assertions.Expect(tablet.Page.Locator(".page-order")).ToBeVisibleAsync();
        Assert.Contains("#/order/", tablet.Page.Url);
    }

    [Fact]
    public async Task A_new_tablet_asks_a_manager_approves_it_by_its_code_and_staff_sign_in()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var manager = await node.AddAsync("Hamza", RestaurantNode.StaffPin);
        var tablet = await node.AddUnknownAsync(820, 1180);
        await tablet.PictureAsync("start-1-connect");
        await Readable.CheckAsync(tablet, "connect");
        await tablet.FillAsync("Device name", "Roof tablet");
        await tablet.PressAsync("Request approval");
        await tablet.SeesAsync("Waiting for approval");
        var code = await tablet.Page.Locator(".device-code").TextContentAsync();
        await tablet.PictureAsync("start-2-waiting");

        await manager.GoToAsync("Settings");
        await Assertions.Expect(manager.Page.Locator(".row.waiting")).ToContainTextAsync(code!);
        await manager.PictureAsync("settings");
        await manager.PressExactlyAsync("Approve");
        await manager.Page.Locator("dialog button.main").ClickAsync();

        await tablet.SeesAsync("Select your account");
        await tablet.PictureAsync("start-3-people");
        await tablet.PressAsync("Sana");
        foreach (var digit in "1111") await tablet.PressExactlyAsync($"{digit}");
        await tablet.PressExactlyAsync("✓");
        await tablet.SeesAsync("Incorrect PIN.");
        await tablet.PictureAsync("start-4-pin");
        await tablet.PressExactlyAsync("Switch account");
        await tablet.SignInAsync("Sana", RestaurantNode.StaffPin);

        // A waiter cannot reach what is only for a manager, also not by its address.
        await Assertions.Expect(tablet.Page.GetByRole(AriaRole.Link)).ToHaveTextAsync(["Tables", "Takeaway and phone", "Kitchen"]);
        await tablet.Page.GotoAsync("/#/menu");
        await Assertions.Expect(tablet.TableCard("1")).ToBeVisibleAsync();
        await tablet.PressAsync("Sign out");
        await tablet.SeesAsync("Select your account");
    }

    [Fact]
    public async Task A_tablet_waits_until_the_site_is_set_up()
    {
        await using var node = await App.Site.Tests.TestNode.StartAsync();
        await using var tablet = await browser.OpenAsync(node.Node.Address);
        await tablet.Page.GotoAsync("/");
        await tablet.SeesAsync("is not set up yet.");
    }

    [Fact]
    public async Task A_blocked_tablet_shows_that_it_is_blocked()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var manager = await node.AddAsync("Hamza", RestaurantNode.StaffPin);
        var tablet = await node.AddAsync("Sana", RestaurantNode.StaffPin);
        await manager.GoToAsync("Settings");
        await manager.Page.Locator(".row", new() { HasText = "Tablet 2" }).GetByRole(AriaRole.Button, new() { Name = "Block" }).ClickAsync();
        await manager.FillAsync("Reason", "Lost");
        await manager.Page.Locator("dialog button.danger").ClickAsync();
        await tablet.SeesAsync("This device is blocked.");
    }
}
