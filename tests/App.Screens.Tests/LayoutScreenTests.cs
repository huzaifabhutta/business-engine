using Engine.Contracts.Pages;
using Microsoft.Playwright;

namespace App.Screens.Tests;

/// <summary>People arrange the dashboard and the insights as they need them.</summary>
[Trait("Speed", "Slow")]
public sealed class LayoutScreenTests(Browser browser)
{
    private static readonly string[] Original = ["figures", "now", "hours", "attention", "items", "payments"];

    [Fact]
    public async Task Blocks_are_dragged_resized_hidden_and_added_and_nothing_counts_before_it_is_saved()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var owner = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin, 1280, 900, "2");
        await CashScreenTests.PayInCashAsync(owner, "4", naan: 1);
        await owner.GoToAsync("Dashboard");
        await ShowsAsync(owner, Original);

        await owner.PressExactlyAsync("Customize");
        await owner.PictureAsync("layout-editing");
        await Readable.CheckBothAsync(owner, "dashboard while it is arranged", "layout-editing-ur");

        // Another language draws the page again.
        await owner.PressExactlyAsync("Customize");
        await DragAsync(owner, "payments", "hours", isAfter: false);
        await ShowsAsync(owner, ["figures", "now", "payments", "hours", "attention", "items"]);
        await DragAsync(owner, "figures", "now", isAfter: true);
        await ShowsAsync(owner, ["now", "figures", "payments", "hours", "attention", "items"]);
        await owner.PressExactlyAsync("Cancel");
        await ShowsAsync(owner, Original);

        await owner.PressExactlyAsync("Customize");
        await DragAsync(owner, "payments", "hours", isAfter: false);
        await owner.PressExactlyAsync("Hide Live status");
        await owner.Page.GetByLabel("Width of Top items").SelectOptionAsync("Full width");
        await owner.PressAsync("+ Peak hours");
        await owner.PressExactlyAsync("Save");
        await owner.SeesAsync("Layout saved");
        await ShowsAsync(owner, ["figures", "payments", "hours", "attention", "items", "week"]);
        await Assertions.Expect(Block(owner, "items")).ToHaveClassAsync("block wide-6");

        // There are too few sales for the insights, and the block says so.
        await Assertions.Expect(Block(owner, "week")).ToContainTextAsync("orders that insights need");
        await owner.Page.ReloadAsync();
        await ShowsAsync(owner, ["figures", "payments", "hours", "attention", "items", "week"]);
        await Readable.CheckBothAsync(owner, "arranged dashboard", "layout-arranged-ur");

        await owner.PressExactlyAsync("Customize");
        await owner.PressExactlyAsync("Reset to default");
        await owner.PressExactlyAsync("Save");
        await owner.SeesAsync("Layout saved");
        await ShowsAsync(owner, Original);
        Assert.Null((await node.Node.Counter.AskAsync(new ReadPageLayout("dashboard"))).Blocks);
    }

    [Fact]
    public async Task The_arrows_do_the_same_with_the_keyboard_and_the_focus_stays_with_the_block()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var owner = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin, 1280, 900, "2");
        await owner.GoToAsync("Dashboard");
        await owner.PressExactlyAsync("Customize");
        var up = owner.Page.GetByRole(AriaRole.Button, new() { Name = "Move Top items up", Exact = true });
        await up.FocusAsync();
        foreach (var expected in new string[][] { ["figures", "now", "hours", "items", "attention", "payments"], ["figures", "now", "items", "hours", "attention", "payments"] })
        {
            await owner.Page.Keyboard.PressAsync("Enter");
            await ShowsAsync(owner, expected);
            await Assertions.Expect(up).ToBeFocusedAsync();
        }

        await Assertions.Expect(owner.Page.Locator(".unseen[aria-live]")).ToHaveTextAsync("Top items: position 3 of 6");
        await Assertions.Expect(owner.Page.GetByRole(AriaRole.Button, new() { Name = "Move Key figures up", Exact = true })).ToBeDisabledAsync();

        // What is inside a block is not in the way of whoever goes through the page with the keyboard.
        Assert.Equal(6, await owner.Page.Locator(".block-content[inert]").CountAsync());
    }

    [Fact]
    public async Task A_finger_moves_a_block_on_a_phone_and_the_page_scrolls_along()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var owner = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin, 390, 844, "2");
        await owner.GoToAsync("Dashboard");
        await owner.PressExactlyAsync("Customize");
        await owner.PictureAsync("layout-editing-390");
        await Readable.CheckBothAsync(owner, "dashboard while it is arranged on a phone", "layout-editing-390-ur");
        await owner.PressExactlyAsync("Customize");

        var handle = (await Block(owner, "figures").Locator(".handle").BoundingBoxAsync())!;
        var touch = await owner.Page.Context.NewCDPSessionAsync(owner.Page);
        await TouchAsync("touchStart", handle.X + 20, handle.Y + 20);
        await TouchAsync("touchMove", handle.X + 20, handle.Y + 60);
        await TouchAsync("touchMove", handle.X + 20, 770);
        await owner.Page.WaitForFunctionAsync("() => document.querySelector('.page').scrollTop > 500");
        await TouchAsync("touchMove", handle.X + 20, 450);

        // The page stands still again as soon as the finger leaves the edge.
        await owner.Page.WaitForTimeoutAsync(300);
        var over = owner.Page.Locator("[data-drop]");
        await Assertions.Expect(over).ToHaveCountAsync(1);
        var name = await over.GetAttributeAsync("data-block");
        Assert.Contains(name, new[] { "hours", "attention", "items", "payments" });
        await TouchAsync("touchEnd", null, null);
        await Assertions.Expect(owner.Page.Locator("[data-lifted]")).ToHaveCountAsync(0);
        var names = await NamesAsync(owner);
        Assert.Equal(1, Math.Abs(Array.IndexOf(names, "figures") - Array.IndexOf(names, name)));
        Assert.Equal("now", names[0]);

        Task TouchAsync(string type, float? x, float? y) =>
            touch.SendAsync("Input.dispatchTouchEvent", new() { ["type"] = type, ["touchPoints"] = x is null ? Array.Empty<object>() : new object[] { new { x, y } } });
    }

    [Fact]
    public async Task A_layout_follows_the_person_to_another_device_and_nobody_else_sees_it()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var first = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin, 1280, 900, "2");
        await first.GoToAsync("Insights");
        await first.GoToAsync("Dashboard");
        await first.PressExactlyAsync("Customize");
        await first.PressExactlyAsync("Hide Payments received");
        await first.PressExactlyAsync("Save");
        await first.SeesAsync("Layout saved");

        var second = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin, 390, 844);
        await second.GoToAsync("Dashboard");
        await ShowsAsync(second, ["figures", "now", "hours", "attention", "items"]);

        // What an item earns is not for a manager, so nobody offers it.
        var manager = await node.AddAsync("Hamza", RestaurantNode.StaffPin, 1280, 900);
        await manager.GoToAsync("Dashboard");
        await ShowsAsync(manager, Original);
        await manager.PressExactlyAsync("Customize");
        await Assertions.Expect(manager.Page.Locator(".block-library button")).ToHaveTextAsync(
            ["+ Top prioritiesFrom Insights, last 4 weeks", "+ Peak hoursFrom Insights, last 4 weeks", "+ Employees to reviewFrom Insights, last 4 weeks"]);
        await first.PressExactlyAsync("Customize");
        await Assertions.Expect(first.Page.Locator(".block-library button", new() { HasText = "Items by profit" })).ToHaveCountAsync(1);
    }

    [Fact]
    public async Task A_block_of_a_later_version_appears_by_itself_and_one_that_is_gone_disturbs_nobody()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        await node.Node.Counter.SendAsync(new SavePageLayout("dashboard", [new("payments", 6, false), new("was-removed", 2, false), new("hours", 6, false), new("now", 6, true)]));
        var owner = await node.AddAsync("Ayesha", RestaurantNode.OwnerPin, 1280, 900, "2");
        await owner.GoToAsync("Dashboard");
        await ShowsAsync(owner, ["payments", "hours", "figures", "attention", "items"]);
    }

    /// <summary>Nobody has to wait for the mouse to be quick: each step is one that a hand makes.</summary>
    private static async Task DragAsync(Tablet tablet, string name, string beside, bool isAfter)
    {
        var handle = Block(tablet, name).Locator(".handle");
        await handle.ScrollIntoViewIfNeededAsync();
        var from = (await handle.BoundingBoxAsync())!;
        await tablet.Page.Mouse.MoveAsync(from.X + 20, from.Y + 20);
        await tablet.Page.Mouse.DownAsync();
        await tablet.Page.Mouse.MoveAsync(from.X + 40, from.Y + 10, new() { Steps = 3 });
        await Assertions.Expect(tablet.Page.Locator("[data-lifted]")).ToHaveCountAsync(1);
        var to = (await Block(tablet, beside).BoundingBoxAsync())!;
        var isRow = to.Width > 1_000;
        await tablet.Page.Mouse.MoveAsync(to.X + (isRow ? to.Width / 2 : to.Width * (isAfter ? .8f : .2f)), to.Y + to.Height * (isRow ? isAfter ? .8f : .2f : .5f), new() { Steps = 6 });
        await Assertions.Expect(Block(tablet, beside)).ToHaveAttributeAsync("data-drop", isAfter ? "after" : "before");
        if (!isAfter) await tablet.PictureAsync($"layout-dragging-{name}");
        await tablet.Page.Mouse.UpAsync();
    }

    private static ILocator Block(Tablet tablet, string name) => tablet.Page.Locator($"[data-block='{name}']");

    private static async Task<string[]> NamesAsync(Tablet tablet) => await tablet.Page.Locator("[data-block]").EvaluateAllAsync<string[]>("all => all.map(b => b.dataset.block)");

    private static async Task ShowsAsync(Tablet tablet, string[] names)
    {
        await tablet.Page.WaitForFunctionAsync(
            "names => JSON.stringify([...document.querySelectorAll('[data-block]')].map(b => b.dataset.block)) === names", System.Text.Json.JsonSerializer.Serialize(names), new() { Timeout = 6_000 });
    }
}
