using App.Screens.Tests;
using Engine.Contracts.Calls;
using Engine.Contracts.Orders;
using Engine.Contracts.Security;
using Engine.Storage.Tests;
using Microsoft.Playwright;
using Modules.Restaurant.Tables;
using Modules.SelfOrdering;
using Modules.SelfOrdering.Acceptance;
using Modules.SelfOrdering.Spots;

namespace App.Cloud.Tests.Guests;

/// <summary>The staff at the site, and guests with their phones, each in a browser of their own.</summary>
[Trait("Speed", "Slow")]
public sealed class GuestStaffTests(PostgresServer server, Browser browser) : IAsyncLifetime
{
    private GuestPlace _place = null!;

    public async ValueTask InitializeAsync() => _place = await GuestPlace.OpenAsync(server);

    public ValueTask DisposeAsync() => _place.DisposeAsync();

    [Fact]
    public async Task Orders_and_calls_of_guests_are_seen_on_every_page_and_answered_there()
    {
        await using var waiter = await _place.SignInAsync(browser, "Sana", StaffRole.Operator, width: 820, height: 1180);
        using var ali = _place.Phone(_place.One);
        using var zara = _place.Phone(_place.Two);
        var line = waiter.Page.Locator(".guest-line");
        await Assertions.Expect(line).ToBeHiddenAsync();
        await ali.OrderAsync(GuestPhone.Choice(_place.Diner.Naan, _place.Diner.Plain, 40, 3, "کم گھی"));
        await Assertions.Expect(line).ToContainTextAsync("Guest orders: 1");
        await zara.CallAsync(CallTopics.Bill);
        foreach (var tab in new[] { "Takeaway and phone", "Kitchen", "Tables" })
        {
            await waiter.GoToAsync(tab);
            await Assertions.Expect(line).ToContainTextAsync("Service calls: 1");
        }

        await waiter.PictureAsync("staff-1-line");
        await line.ClickAsync();
        var (order, call) = (waiter.Page.Locator(".guest-card", new() { HasText = "Table 1" }), waiter.Page.Locator(".guest-card", new() { HasText = "Table 2" }));
        await Assertions.Expect(order).ToContainTextAsync("3Naan");
        await Assertions.Expect(order).ToContainTextAsync("کم گھی");
        await Assertions.Expect(order).ToContainTextAsync("Rs 120");
        await Assertions.Expect(call).ToContainTextAsync("Bill requested");
        await waiter.PictureAsync("staff-2-list");

        await call.GetByRole(AriaRole.Button, new() { Name = "Accept call" }).ClickAsync();
        await Assertions.Expect(call).ToHaveCountAsync(0);
        Assert.Empty(await _place.Site.AskAsync(new ListCalls()));
        await order.GetByRole(AriaRole.Button, new() { Name = "Accept" }).ClickAsync();
        await Assertions.Expect(waiter.Page.Locator("dialog")).ToHaveCountAsync(0);
        await Assertions.Expect(line).ToBeHiddenAsync();
        await waiter.TableSaysAsync("1", "Guest order");
        Assert.Single(await _place.Site.AskAsync(new ListOpenOrders()));

        // The next one is refused with a reason. What was typed stays while something else arrives.
        await zara.OrderAsync(GuestPhone.Choice(_place.Diner.Naan, _place.Diner.Plain, 40));
        await line.ClickAsync();
        await call.GetByRole(AriaRole.Button, new() { Name = "Decline" }).ClickAsync();
        await waiter.FillAsync("Reason", "Nobody sits there");
        await ali.CallAsync(CallTopics.Staff);
        await Assertions.Expect(order).ToContainTextAsync("Waiter requested");
        await Assertions.Expect(waiter.Page.GetByLabel("Reason")).ToHaveValueAsync("Nobody sits there");
        await Assertions.Expect(waiter.Page.GetByLabel("Reason")).ToBeFocusedAsync();
        await waiter.PictureAsync("staff-3-refuse");
        await call.GetByRole(AriaRole.Button, new() { Name = "Decline" }).ClickAsync();
        await Assertions.Expect(call).ToHaveCountAsync(0);
        await Requests.HandoverSite.UntilAsync(
            async () => (await zara.StateAsync()).GetProperty("requests")[0].GetProperty("reason").GetString() == "Nobody sits there", 8, "The guest never read why.", 250);
    }

    [Fact]
    public async Task Codes_are_printed_for_all_tables_or_one_and_a_replaced_one_opens_nothing_any_more()
    {
        await using var owner = await _place.SignInAsync(browser, "Ayesha", StaffRole.Owner);
        await owner.Page.AddInitScriptAsync("window.printed = 0; window.print = () => { window.printed++; };");
        await owner.Page.ReloadAsync();
        await owner.GoToAsync("Floor plan");
        await owner.PressAsync("Table QR codes");
        await owner.SeesAsync("Confirm every guest order");
        await Readable.CheckBothAsync(owner, "codes");
        await owner.PictureAsync("staff-4-codes");

        // A new table has no code yet, and gets one with the first print.
        await _place.Site.SendAsync(new SaveTable(_place.Diner.One with { TableId = Guid.NewGuid(), Name = "3" }));
        await owner.SeesAsync("The code is created when it is printed");
        await owner.PressAsync("Print all codes");
        var cards = owner.Page.Locator(".code-card");
        await Assertions.Expect(cards).ToHaveCountAsync(3);
        await owner.PressExactlyAsync("Print");
        Assert.Equal(1, await owner.Page.EvaluateAsync<int>("() => window.printed"));
        await owner.PictureAsync("staff-5-print");
        await owner.Page.EmulateMediaAsync(new() { Media = Media.Print });
        await Assertions.Expect(owner.Page.Locator("header")).ToBeHiddenAsync();
        await owner.PictureAsync("staff-6-paper");
        await owner.Page.EmulateMediaAsync(new() { Media = Media.Screen });

        var one = cards.Filter(new() { HasText = "Table 1" }).Locator("svg");
        var link = (await one.GetAttributeAsync("aria-label"))!;
        Assert.Equal($"{_place.Site.Cloud.Address}order#{_place.One}", link);
        var expected = (await _place.Site.AskAsync(new DrawCodes($"{_place.Site.Cloud.Address}order", _place.Diner.One.TableId)))[0].Rows;
        Assert.Equal(expected, await one.EvaluateAsync<string[]>(
            """
            svg => {
              const [path, size] = [svg.querySelector("path"), svg.viewBox.baseVal.width];
              const numbers = [...Array(size).keys()];
              return numbers.map(y => numbers.map(x => path.isPointInFill(new DOMPoint(x + 0.5, y + 0.5)) ? "1" : "0").join(""));
            }
            """));
        await using var phone = await browser.OpenAsync(_place.Site.Cloud.Address, 360, 640);
        await phone.Page.GotoAsync(link);
        await phone.SeesAsync("Table 1");

        // Codes that were printed before the address changed still open the menu.
        await phone.Page.GotoAsync("about:blank");
        await phone.Page.GotoAsync(link.Replace("/order#", "/o#", StringComparison.Ordinal));
        await phone.SeesAsync("Table 1");
        Assert.Equal(link, phone.Page.Url);

        await owner.PressExactlyAsync("Back");
        await owner.Page.Locator(".menu-table tr", new() { HasText = "Table 1" }).GetByRole(AriaRole.Button, new() { Name = "Replace code" }).ClickAsync();
        await owner.SeesAsync("stops working");
        await owner.Page.Locator("dialog .danger").ClickAsync();
        await Assertions.Expect(cards).ToHaveCountAsync(1);
        await Assertions.Expect(one).Not.ToHaveAttributeAsync("aria-label", link);
        await phone.SeesAsync("This code is no longer valid.");
        await phone.Page.GotoAsync((await one.GetAttributeAsync("aria-label"))!);
        await phone.SeesAsync("Chicken Karahi");
    }

    [Fact]
    public async Task The_staff_see_a_paused_table_and_allow_its_orders_again()
    {
        await using var waiter = await _place.SignInAsync(browser, "Sana", StaffRole.Operator, width: 820, height: 1180);
        var phones = Enumerable.Range(0, 3).Select(_ => _place.Phone(_place.One)).ToArray();
        foreach (var phone in phones) Assert.Equal("done", GuestPhone.Refusal(await phone.OrderAsync(GuestPhone.Choice(_place.Diner.Naan, _place.Diner.Plain, 40))));
        var line = waiter.Page.Locator(".guest-line");
        await Assertions.Expect(line).ToContainTextAsync("Guest orders: 3");
        await Assertions.Expect(line).ToContainTextAsync("Service calls: 1");
        await line.ClickAsync();
        await waiter.SeesAsync("Guest orders paused");
        await waiter.PictureAsync("staff-7-paused");
        await Readable.CheckAsync(waiter, "paused table");
        await waiter.PressExactlyAsync("Allow orders");
        await Assertions.Expect(waiter.Page.Locator(".guest-card.call")).ToHaveCountAsync(0);
        await Requests.HandoverSite.UntilAsync(
            async () => !(await phones[0].StateAsync()).GetProperty("isPaused").GetBoolean(), 8, "The table stayed paused.", 250);
        foreach (var phone in phones) phone.Dispose();
    }

    [Fact]
    public async Task An_owner_sets_how_large_an_order_can_be_without_the_staff()
    {
        await using var owner = await _place.SignInAsync(browser, "Ayesha", StaffRole.Owner);
        await owner.GoToAsync("Floor plan");
        await owner.PressAsync("Table QR codes");
        await owner.FillAsync("Maximum amount without confirmation", "10,000");
        await owner.FillAsync("Maximum number of items without confirmation", "20");
        await owner.PressExactlyAsync("Save");
        await Requests.HandoverSite.UntilAsync(
            async () => await _place.Site.AskAsync(new ReadAcceptance()) == new Acceptance(false, 10_000, 20), 8, "The limits were not saved.", 100);
        await owner.PictureAsync("staff-8-limits");
        await owner.PressExactlyAsync("Back");
        await owner.PressAsync("Table QR codes");
        await Assertions.Expect(owner.Page.GetByLabel("Maximum amount without confirmation")).ToHaveValueAsync("10000");
        await Assertions.Expect(owner.Page.GetByLabel("Maximum number of items without confirmation")).ToHaveValueAsync("20");
        await owner.FillAsync("Maximum amount without confirmation", "0");
        await owner.PressExactlyAsync("Save");
        await owner.SeesAsync("Enter a limit greater than zero");
        await owner.FillAsync("Maximum amount without confirmation", "");
        await owner.PressExactlyAsync("Save");
        await Requests.HandoverSite.UntilAsync(
            async () => await _place.Site.AskAsync(new ReadAcceptance()) == new Acceptance(false, null, 20), 8, "The limit was not taken away.", 100);
    }

    [Fact]
    public async Task An_owner_stops_and_starts_orders_by_phone_and_the_paper_on_the_tables_stays_good()
    {
        await using var owner = await _place.SignInAsync(browser, "Ayesha", StaffRole.Owner);
        await using var phone = await browser.OpenAsync(_place.Site.Cloud.Address, 360, 640);
        await phone.Page.GotoAsync($"/o#{_place.One}");
        await phone.SeesAsync("Chicken Karahi");
        await owner.GoToAsync("Floor plan");
        await owner.PressAsync("Table QR codes");
        await owner.PressAsync("Disable guest ordering");
        await owner.Page.Locator("dialog .danger").ClickAsync();
        await owner.SeesAsync("Guests scan the code on their table");
        await phone.SeesAsync("This code is no longer valid.");
        await owner.PressAsync("Enable guest ordering");
        await owner.SeesAsync("Code active");
        await Requests.HandoverSite.UntilAsync(
            async () =>
            {
                using var other = _place.Phone(_place.One);
                return GuestPhone.Refusal(await other.StateAsync()) == "done";
            },
            8, "The paper on the table does not work any more.", 250);

        // A table with another name keeps its paper, and guests read the new name.
        await owner.GoToAsync("Floor plan");
        await owner.Page.Locator(".table", new() { HasText = "1" }).First.ClickAsync();
        await owner.FillAsync("Name or number", "Window");
        await owner.PressExactlyAsync("Save");
        await owner.SeesAsync("Saved");
        await Requests.HandoverSite.UntilAsync(
            async () => await _place.Site.Pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM selfordering_spots WHERE name = 'Table Window'") == 1, 8, "The cloud never got the name.");
        await phone.Page.ReloadAsync();
        await Assertions.Expect(phone.Page.Locator("header")).ToContainTextAsync("Table Window");
    }
}
