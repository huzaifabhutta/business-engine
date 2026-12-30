using Microsoft.Playwright;
using Modules.Restaurant.Tables;

namespace App.Screens.Tests;

/// <summary>Someone presses a button at the moment when a change from another device arrives.</summary>
[Trait("Speed", "Slow")]
public sealed class TouchTests(Browser browser)
{
    [Fact]
    public async Task A_press_still_counts_when_a_change_arrives_before_the_finger_is_lifted()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var tablet = await node.AddAsync("Sana", RestaurantNode.StaffPin);
        await PutFingerOnAsync(tablet, "4");
        await AddTableAsync(node, tablet);

        await tablet.Page.Mouse.UpAsync();
        await tablet.SeesAsync("Table 4");
        await tablet.PressExactlyAsync("Back");
        await Assertions.Expect(tablet.TableCard("13")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task A_change_that_waited_for_a_finger_is_shown_when_the_finger_moved_away()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var tablet = await node.AddAsync("Sana", RestaurantNode.StaffPin);
        await PutFingerOnAsync(tablet, "4");
        await AddTableAsync(node, tablet);

        await tablet.Page.Mouse.MoveAsync(1, 799);
        await tablet.Page.Mouse.UpAsync();
        await Assertions.Expect(tablet.TableCard("13")).ToBeVisibleAsync();
        await tablet.PressTableAsync("13");
        await tablet.SeesAsync("Table 13");
    }

    [Fact]
    public async Task A_touch_opens_the_table_that_was_touched_although_a_new_one_moves_the_others()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var tablet = await node.AddAsync("Sana", RestaurantNode.StaffPin);
        var screen = await tablet.Page.Context.NewCDPSessionAsync(tablet.Page);
        await screen.SendAsync("Emulation.setTouchEmulationEnabled", new() { ["enabled"] = true });
        await tablet.TableCard("4").WaitForAsync();
        var place = await tablet.Page.EvaluateAsync<float[]>("() => { const b = document.querySelector(\"[data-table='4']\").getBoundingClientRect(); return [b.x + b.width / 2, b.y + b.height / 2]; }");

        // Playwright can only tap. Here the finger has to stay for a moment.
        await screen.SendAsync("Input.dispatchTouchEvent", new() { ["type"] = "touchStart", ["touchPoints"] = new[] { new { x = place[0], y = place[1] } } });
        await AddTableAsync(node, tablet, "0", 100);
        await screen.SendAsync("Input.dispatchTouchEvent", new() { ["type"] = "touchEnd", ["touchPoints"] = Array.Empty<object>() });

        await tablet.SeesAsync("Table 4");
        await tablet.PressExactlyAsync("Back");
        await Assertions.Expect(tablet.TableCard("0")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task A_finger_that_rests_on_the_old_page_while_the_language_changes_does_not_leave_an_empty_page()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var tablet = await node.AddAsync("Sana", RestaurantNode.StaffPin);
        await tablet.TableCard("1").WaitForAsync();
        var isFingerDown = new TaskCompletionSource();
        await tablet.Page.RouteAsync("**/v1/site?*", async route =>
        {
            await isFingerDown.Task;
            await route.ContinueAsync();
        });
        await tablet.Page.RunAndWaitForResponseAsync(
            async () =>
            {
                await tablet.PressExactlyAsync("اردو");
                await PutFingerOnAsync(tablet, "1");
                isFingerDown.SetResult();
            },
            response => response.Url.Contains("/v1/site?", StringComparison.Ordinal));

        // Everything for the new page is here before the finger is lifted.
        await tablet.Page.WaitForTimeoutAsync(500);
        await tablet.Page.Mouse.UpAsync();
        await Assertions.Expect(tablet.Page.GetByPlaceholder("مینو میں تلاش کریں")).ToBeVisibleAsync();
    }

    private static async Task PutFingerOnAsync(Tablet tablet, string table)
    {
        await tablet.TableCard(table).HoverAsync();
        await tablet.Page.Mouse.DownAsync();
    }

    private static async Task AddTableAsync(RestaurantNode node, Tablet tablet, string name = "13", int drawing = 300)
    {
        var area = (await node.Node.Counter.AskAsync(new ListTables())).Areas[0].AreaId;
        await tablet.Page.RunAndWaitForResponseAsync(
            () => node.Node.Counter.SendAsync(new SaveTable(new Table(Guid.NewGuid(), area, name, 4, true))),
            response => response.Url.EndsWith("ListTables", StringComparison.Ordinal));

        // The page has the answer. Now it needs a moment to draw it.
        await tablet.Page.WaitForTimeoutAsync(drawing);
    }
}
