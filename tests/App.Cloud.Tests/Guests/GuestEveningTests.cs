using App.Screens;
using App.Screens.Tests;
using Engine.Contracts.Orders;
using Engine.Contracts.Security;
using Engine.Storage.Tests;
using Microsoft.Playwright;
using Modules.Restaurant.Kitchen;

namespace App.Cloud.Tests.Guests;

/// <summary>Everybody has a browser of their own: two guests at one table, the waiter, the kitchen and the counter.</summary>
[Trait("Speed", "Slow")]
public sealed class GuestEveningTests(PostgresServer server, Browser browser)
{
    [Fact]
    public async Task Two_phones_at_one_table_and_the_staff_play_everything_from_the_first_scan_to_the_paid_bill()
    {
        await using var place = await GuestPlace.OpenAsync(server);
        var diner = place.Diner;
        await place.Site.SendAsync(new SavePlace(new Place(Guid.NewGuid(), "Kitchen", 1, true, false, true, [diner.Main.GroupId, diner.Bread.GroupId])));
        await using var waiter = await place.SignInAsync(browser, "Sana", StaffRole.Operator, width: 820, height: 1180);
        await using var counter = await place.SignInAsync(browser, "Hamza", StaffRole.Manager, station: "2");
        await using var kitchen = await place.SignInAsync(browser, "Sana", StaffRole.Operator);
        await kitchen.GoToAsync("Kitchen");
        await using var ali = await browser.OpenAsync(place.Site.Cloud.Address, 360, 640);
        await using var zara = await browser.OpenAsync(place.Site.Cloud.Address, 360, 640);
        foreach (var phone in new[] { ali, zara }) await phone.Page.GotoAsync($"{ScreenPages.GuestAddress}#{place.One}");
        var (tickets, line) = (kitchen.Page.Locator(".job"), waiter.Page.Locator(".guest-line"));

        // Nothing is cooked before the staff have seen that somebody really sits there.
        await OrderAsync(ali, "Chicken Karahi", "Full");
        await ali.SeesAsync("Waiting for confirmation");
        await Assertions.Expect(line).ToContainTextAsync("Guest orders: 1");
        await Assertions.Expect(tickets).ToHaveCountAsync(0);
        Assert.Empty(await place.Site.AskAsync(new ListOpenOrders()));
        await AcceptAsync(waiter);
        await ali.SeesAsync("In preparation");
        await Assertions.Expect(tickets).ToHaveCountAsync(1);
        await Assertions.Expect(tickets.First).ToContainTextAsync("Table 1");
        await Assertions.Expect(tickets.First).ToContainTextAsync("Chicken Karahi");

        // The second phone is new, so somebody looks at it too. Then both are on one bill, and each sees all of it.
        await OrderAsync(zara, "Naan");
        await Assertions.Expect(line).ToContainTextAsync("Guest orders: 1");
        await Assertions.Expect(tickets).ToHaveCountAsync(1);
        await AcceptAsync(waiter);
        await Assertions.Expect(tickets).ToHaveCountAsync(2);
        foreach (var phone in new[] { ali, zara })
        {
            await Assertions.Expect(phone.Page.Locator(".guest-card")).ToHaveCountAsync(1);
            await Assertions.Expect(phone.Page.Locator(".guest-card")).ToContainTextAsync("Chicken Karahi");
            await Assertions.Expect(phone.Page.Locator(".guest-card")).ToContainTextAsync("Naan");
            await Assertions.Expect(phone.Page.Locator(".guest-total")).ToContainTextAsync("Rs 1,840");
        }

        // What they add later goes straight to the kitchen.
        await OrderAsync(ali, "Naan");
        await Assertions.Expect(tickets).ToHaveCountAsync(3);
        await Assertions.Expect(line).ToBeHiddenAsync();
        await Assertions.Expect(zara.Page.Locator(".guest-total")).ToContainTextAsync("Rs 1,880");
        await ali.PictureAsync("evening-guest-1");
        await kitchen.PictureAsync("evening-guest-2-kitchen");

        await zara.PressExactlyAsync("Service");
        await zara.PressAsync("Request bill");
        await Assertions.Expect(line).ToContainTextAsync("Service calls: 1");
        await line.ClickAsync();
        await waiter.SeesAsync("Bill requested");
        await waiter.PressAsync("Accept call");
        await zara.SeesAsync("A member of staff is on the way.");

        await Assertions.Expect(counter.TableCard("1")).ToContainTextAsync("Rs 1,880");
        await counter.PressTableAsync("1");
        await counter.PressExactlyAsync("Pay");
        await counter.PictureAsync("evening-guest-3-pay");
        await counter.Page.Locator(".pay-totals button").First.ClickAsync();
        await counter.PressAsync("Charge Rs");

        // 1,880 with the 16 % for cash.
        await Assertions.Expect(counter.Page.Locator(".receipt")).ToContainTextAsync("2180.80");
        Assert.Empty(await place.Site.AskAsync(new ListOpenOrders()));
        await zara.PressExactlyAsync("✕");
        await zara.SeesAsync("Paid. Thank you.");
        await zara.PictureAsync("evening-guest-4-paid");

        // Whoever still has the page open at home cannot send anything to the kitchen.
        await OrderAsync(ali, "Naan");
        await ali.SeesAsync("Waiting for confirmation");
        await Assertions.Expect(line).ToContainTextAsync("Guest orders: 1");
        await Assertions.Expect(tickets).ToHaveCountAsync(3);
        Assert.Empty(await place.Site.AskAsync(new ListOpenOrders()));
        await line.ClickAsync();
        await waiter.PressExactlyAsync("Decline");
        await waiter.FillAsync("Reason", "Nobody sits there");
        await waiter.PressExactlyAsync("Decline");
        await ali.SeesAsync("Nobody sits there");
        await Assertions.Expect(tickets).ToHaveCountAsync(3);
    }

    private static async Task OrderAsync(Tablet phone, string dish, string? size = null)
    {
        await phone.PressExactlyAsync("Menu");
        await phone.PressAsync(dish);
        if (size is not null) await phone.Page.Locator("dialog .segments label", new() { HasText = size }).ClickAsync();
        await phone.Page.Locator("dialog .main").ClickAsync();
        await phone.PressAsync("View order");
        await phone.PressAsync("Send order");
        await phone.SeesAsync("Order sent.");
    }

    private static async Task AcceptAsync(Tablet waiter)
    {
        await waiter.Page.Locator(".guest-line").ClickAsync();
        await waiter.PressExactlyAsync("Accept");
        await Assertions.Expect(waiter.Page.Locator("dialog")).ToHaveCountAsync(0);
    }
}
