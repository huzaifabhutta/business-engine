using App.Screens.Tests;
using Engine.Contracts.Calls;
using Engine.Contracts.Devices;
using Engine.Contracts.Orders;
using Engine.Contracts.Security;
using Engine.Storage.Tests;
using Microsoft.Playwright;
using Modules.Restaurant.Tables;
using Modules.SelfOrdering;
using Modules.SelfOrdering.Spots;

namespace App.Cloud.Tests.Guests;

/// <summary>The staff at the site, and guests with their phones, each in a browser of their own.</summary>
[Trait("Speed", "Slow")]
public sealed class GuestStaffTests(PostgresServer server, Browser browser) : IAsyncLifetime
{
    private const string Pin = "73164208";

    private GuestPlace _place = null!;

    public async ValueTask InitializeAsync() => _place = await GuestPlace.OpenAsync(server);

    public ValueTask DisposeAsync() => _place.DisposeAsync();

    [Fact]
    public async Task Orders_and_calls_of_guests_are_seen_on_every_page_and_answered_there()
    {
        await using var waiter = await SignInAsync("Sana", StaffRole.Operator, 820, 1180);
        using var ali = _place.Phone(_place.One);
        using var zara = _place.Phone(_place.Two);
        var line = waiter.Page.Locator(".guest-line");
        await Assertions.Expect(line).ToBeHiddenAsync();
        await ali.OrderAsync(GuestPhone.Choice(_place.Diner.Naan, _place.Diner.Plain, 40, 3, "کم گھی"));
        await Assertions.Expect(line).ToContainTextAsync("Orders to accept: 1");
        await zara.CallAsync(CallTopics.Bill);
        foreach (var tab in new[] { "Takeaway & phone", "Kitchen", "Tables" })
        {
            await waiter.GoToAsync(tab);
            await Assertions.Expect(line).ToContainTextAsync("Calls: 1");
        }

        await waiter.PictureAsync("staff-1-line");
        await line.ClickAsync();
        var (order, call) = (waiter.Page.Locator(".guest-card", new() { HasText = "Table 1" }), waiter.Page.Locator(".guest-card", new() { HasText = "Table 2" }));
        await Assertions.Expect(order).ToContainTextAsync("3Naan");
        await Assertions.Expect(order).ToContainTextAsync("کم گھی");
        await Assertions.Expect(order).ToContainTextAsync("Rs 120");
        await Assertions.Expect(call).ToContainTextAsync("Wants the bill");
        await waiter.PictureAsync("staff-2-list");

        await call.GetByRole(AriaRole.Button, new() { Name = "I am going" }).ClickAsync();
        await Assertions.Expect(call).ToHaveCountAsync(0);
        Assert.Empty(await _place.Site.AskAsync(new ListCalls()));
        await order.GetByRole(AriaRole.Button, new() { Name = "Accept" }).ClickAsync();
        await waiter.SeesAsync("Everything is answered.");
        await Assertions.Expect(line).ToBeHiddenAsync();
        await Assertions.Expect(waiter.TableCard("1")).ToContainTextAsync("Guest's phone");
        Assert.Single(await _place.Site.AskAsync(new ListOpenOrders()));

        // The next one is refused with a reason. What was typed stays while something else arrives.
        await zara.OrderAsync(GuestPhone.Choice(_place.Diner.Naan, _place.Diner.Plain, 40));
        await call.GetByRole(AriaRole.Button, new() { Name = "Refuse" }).ClickAsync();
        await waiter.FillAsync("Why?", "Nobody sits there");
        await ali.CallAsync(CallTopics.Staff);
        await Assertions.Expect(order).ToContainTextAsync("Wants a waiter");
        await Assertions.Expect(waiter.Page.GetByLabel("Why?")).ToHaveValueAsync("Nobody sits there");
        await Assertions.Expect(waiter.Page.GetByLabel("Why?")).ToBeFocusedAsync();
        await waiter.PictureAsync("staff-3-refuse");
        await call.GetByRole(AriaRole.Button, new() { Name = "Refuse" }).ClickAsync();
        await Assertions.Expect(call).ToHaveCountAsync(0);
        await Requests.HandoverSite.UntilAsync(
            async () => (await zara.StateAsync()).GetProperty("requests")[0].GetProperty("reason").GetString() == "Nobody sits there", 8, "The guest never read why.", 250);
    }

    [Fact]
    public async Task Codes_are_printed_for_all_tables_or_one_and_a_replaced_one_opens_nothing_any_more()
    {
        await using var owner = await SignInAsync("Ayesha", StaffRole.Owner);
        await owner.Page.AddInitScriptAsync("window.printed = 0; window.print = () => { window.printed++; };");
        await owner.Page.ReloadAsync();
        await owner.GoToAsync("Table plan");
        await owner.PressAsync("Table codes");
        await owner.PictureAsync("staff-4-codes");

        // A new table has no code yet, and gets one with the first print.
        await _place.Site.SendAsync(new SaveTable(_place.Diner.One with { TableId = Guid.NewGuid(), Name = "3" }));
        await owner.SeesAsync("Gets a code when you print it");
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
        Assert.Equal($"{_place.Site.Cloud.Address}o#{_place.One}", link);
        var expected = (await _place.Site.AskAsync(new DrawCodes($"{_place.Site.Cloud.Address}o", _place.Diner.One.TableId)))[0].Rows;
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

        await owner.PressExactlyAsync("Back");
        await owner.Page.Locator(".row", new() { HasText = "Table 1" }).GetByRole(AriaRole.Button, new() { Name = "New code" }).ClickAsync();
        await owner.SeesAsync("opens nothing any more");
        await owner.Page.Locator("dialog .danger").ClickAsync();
        await Assertions.Expect(cards).ToHaveCountAsync(1);
        await Assertions.Expect(one).Not.ToHaveAttributeAsync("aria-label", link);
        await phone.SeesAsync("This code is not in use any more.");
        await phone.Page.GotoAsync((await one.GetAttributeAsync("aria-label"))!);
        await phone.SeesAsync("Chicken Karahi");
    }

    [Fact]
    public async Task An_owner_stops_and_starts_orders_by_phone_and_the_paper_on_the_tables_stays_good()
    {
        await using var owner = await SignInAsync("Ayesha", StaffRole.Owner);
        await using var phone = await browser.OpenAsync(_place.Site.Cloud.Address, 360, 640);
        await phone.Page.GotoAsync($"/o#{_place.One}");
        await phone.SeesAsync("Chicken Karahi");
        await owner.GoToAsync("Table plan");
        await owner.PressAsync("Table codes");
        await owner.PressAsync("Stop orders by phone");
        await owner.Page.Locator("dialog .danger").ClickAsync();
        await owner.SeesAsync("Guests scan the code on their table");
        await phone.SeesAsync("This code is not in use any more.");
        await owner.PressAsync("Use this");
        await owner.SeesAsync("Has a code");
        await Requests.HandoverSite.UntilAsync(
            async () =>
            {
                using var other = _place.Phone(_place.One);
                return GuestPhone.Refusal(await other.StateAsync()) == "done";
            },
            8, "The paper on the table does not work any more.", 250);

        // A table with another name keeps its paper, and guests read the new name.
        await owner.GoToAsync("Table plan");
        await owner.Page.Locator(".table", new() { HasText = "1" }).First.ClickAsync();
        await owner.FillAsync("Name", "Window");
        await owner.PressExactlyAsync("Save");
        await owner.SeesAsync("Saved");
        await Requests.HandoverSite.UntilAsync(
            async () => await _place.Site.Pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM selfordering_spots WHERE name = 'Table Window'") == 1, 8, "The cloud never got the name.");
        await phone.Page.ReloadAsync();
        await Assertions.Expect(phone.Page.Locator("header")).ToContainTextAsync("Table Window");
    }

    private async Task<Tablet> SignInAsync(string name, StaffRole role, int width = 1280, int height = 800)
    {
        _place.Site.Pair.Till.Site.Role = StaffRole.Owner;
        await _place.Site.SendAsync(new SetPin(_place.Site.Pair.Till.Site.Staff[role], new SecretText(Pin)));
        var tablet = await browser.OpenAsync(_place.Site.Address, width, height);
        await tablet.Page.GotoAsync("/");
        await tablet.FillAsync("Name of this device", "Tablet");
        await tablet.PressAsync("Ask for approval");
        await tablet.SeesAsync("Waiting for approval");
        foreach (var device in (await _place.Site.AskAsync(new ListDevices())).Where(d => d.State == DeviceState.Waiting))
            await _place.Site.SendAsync(new ApproveDevice(device.DeviceId, null));
        await tablet.SeesAsync("Who are you?");
        await tablet.SignInAsync(name, Pin);
        return tablet;
    }
}
