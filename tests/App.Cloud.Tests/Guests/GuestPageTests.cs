using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using App.Cloud.Tests.Requests;
using App.Screens;
using App.Screens.Tests;
using Engine.Contracts.Calls;
using Engine.Contracts.Catalog;
using Engine.Contracts.Items;
using Engine.Contracts.Orders;
using Engine.Contracts.Security;
using Engine.Runtime.Items;
using Engine.Runtime.Items.Presentation;
using Engine.Storage.Tests;
using Microsoft.Playwright;
using Modules.Restaurant.Menu;

namespace App.Cloud.Tests.Guests;

/// <summary>Everything happens on a small phone, 360 points wide.</summary>
[Trait("Speed", "Slow")]
public sealed partial class GuestPageTests(PostgresServer server, Browser browser) : IAsyncLifetime
{
    /// <summary>All that a guest loads, without pictures.</summary>
    private const int MostBytes = 500_000;

    private GuestPlace _place = null!;

    public async ValueTask InitializeAsync() => _place = await GuestPlace.OpenAsync(server);

    public ValueTask DisposeAsync() => _place.DisposeAsync();

    [Fact]
    public async Task A_guest_chooses_orders_follows_and_calls_on_a_small_phone()
    {
        await using var phone = await browser.OpenAsync(_place.Site.Cloud.Address, 360, 640);
        var (loaded, addresses) = (new ConcurrentQueue<Task<byte[]>>(), new ConcurrentQueue<string>());
        phone.Page.Response += (_, answer) =>
        {
            addresses.Enqueue(answer.Url);
            if (answer.Status == 200) loaded.Enqueue(answer.BodyAsync());
        };
        await phone.Page.GotoAsync($"{ScreenPages.GuestAddress}#{_place.One}");
        await phone.SeesAsync("Table 1");
        await phone.SeesAsync("Full Rs 1,800");
        await CheckAsync(phone, "guest-1-menu");

        await phone.PressAsync("Chicken Karahi");
        await phone.Page.Locator(".guest-sizes label", new() { HasText = "Full" }).ClickAsync();
        await phone.Page.GetByLabel("Butter").CheckAsync();
        await phone.Page.GetByLabel("Less spicy").CheckAsync();
        await phone.FillAsync("Note for the kitchen", "Less oil");
        await phone.PressExactlyAsync("One more");
        await CheckAsync(phone, "guest-2-dish");
        await AddAsync(phone);
        await phone.SeesAsync("The order has not been sent yet.");
        await phone.PressAsync("Naan");
        await AddAsync(phone);

        // Nothing is lost when the page was closed before it was sent.
        await phone.Page.ReloadAsync();
        await phone.PressAsync("View order");
        await phone.SeesAsync("Chicken Karahi, Full, Butter");
        await phone.SeesAsync("Less spicy, Less oil");

        // The tax is the one of the bill, and it depends on how somebody pays.
        await phone.SeesAsync("Total by cash");
        await CheckAsync(phone, "guest-3-order");
        await phone.PressAsync("Send order");
        await phone.SeesAsync("A member of staff will confirm it.");
        await phone.SeesAsync("Waiting for confirmation");
        await CheckAsync(phone, "guest-4-waiting");

        await AnswerAsync(true, null);
        await phone.SeesAsync("In preparation");
        await phone.SeesAsync("All orders from this table");
        await CheckAsync(phone, "guest-5-accepted");

        await phone.PressAsync("Request bill");
        await phone.SeesAsync("Staff have been notified.");
        await Assertions.Expect(phone.Page.GetByRole(AriaRole.Button, new() { Name = "Request bill" })).ToBeDisabledAsync();
        await CheckAsync(phone, "guest-6-call");
        await HandoverSite.UntilAsync(async () => (await _place.Site.AskAsync(new ListCalls())).Count == 1, 8, "It never arrived.");
        await _place.Site.SendAsync(new EndCall((await _place.Site.AskAsync(new ListCalls()))[0].CallId));
        await phone.SeesAsync("A member of staff is on the way.");
        await Assertions.Expect(phone.Page.GetByRole(AriaRole.Button, new() { Name = "Request bill" })).ToBeEnabledAsync();

        Assert.InRange((await Task.WhenAll(loaded)).Sum(body => body.Length), 10_000, MostBytes);

        // The code is the key to the table, so it never stands in an address that somebody writes down.
        Assert.All(addresses, a => Assert.DoesNotContain(_place.One, a, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Everything_can_be_read_in_urdu_from_right_to_left_and_the_phone_remembers_it()
    {
        await using var phone = await OpenAsync(_place.One);
        await phone.PressExactlyAsync("اردو");
        await Assertions.Expect(phone.Page.Locator("html")).ToHaveAttributeAsync("dir", "rtl");
        await CheckAsync(phone, "guest-urdu-1-menu");
        await phone.PressAsync("Chicken Karahi");
        await CheckAsync(phone, "guest-urdu-2-dish");

        // Also when not everything fits, nobody has to look for the button.
        await Assertions.Expect(phone.Page.Locator(".guest-go")).ToBeInViewportAsync(new() { Ratio = 1 });
        await phone.PressAsync("آرڈر میں شامل کریں");
        await phone.PressAsync("آرڈر دیکھیں");
        await CheckAsync(phone, "guest-urdu-3-order");
        await phone.PressAsync("آرڈر بھیجیں");
        await phone.SeesAsync("تصدیق کا انتظار");
        await CheckAsync(phone, "guest-urdu-4-waiting");
        await phone.PressAsync("ویٹر کو بلائیں");
        await phone.SeesAsync("عملے کو اطلاع مل چکی ہے");
        await CheckAsync(phone, "guest-urdu-5-call");
        await phone.Page.ReloadAsync();
        await phone.SeesAsync("تصدیق کا انتظار");
        await phone.PressAsync("مینو");
        await Assertions.Expect(phone.Page.Locator(".guest-item").First).ToBeVisibleAsync();

        var words = await phone.Page.EvaluateAsync<Dictionary<string, string[]>>("async () => (await import('/screens/apps/guest/words.js')).allWords()");
        Assert.All(Enum.GetNames<FulfilmentStatus>(), status => Assert.Contains($"status.{status}", words.Keys));
        Assert.All(words.Where(w => w.Key != "other-language"), word =>
        {
            Assert.Equal(2, word.Value.Length);
            Assert.Matches(@"\p{IsArabic}", word.Value[1]);
            Assert.Equal(Placeholder().Matches(word.Value[0]).Select(m => m.Value).Order(), Placeholder().Matches(word.Value[1]).Select(m => m.Value).Order());
        });
    }

    [Fact]
    public async Task An_order_without_an_answer_is_sent_again_by_itself_and_only_arrives_once()
    {
        await using var phone = await OpenAsync(_place.One);
        await phone.PressAsync("Naan");
        await AddAsync(phone);
        await phone.PressAsync("View order");

        // The order arrives, but its answer never does.
        var isLost = true;
        await phone.Page.RouteAsync("**/v1/guest/order", async route =>
        {
            if (!isLost)
            {
                await route.ContinueAsync();
                return;
            }

            isLost = false;
            await route.FetchAsync();
            await route.AbortAsync();
        });
        await phone.PressAsync("Send order");
        await phone.SeesAsync("The order will be sent automatically.");
        await phone.SeesAsync("Sending order");
        await phone.SeesAsync("A member of staff will confirm it.");
        await Assertions.Expect(phone.Page.Locator(".guest-card")).ToHaveCountAsync(1);
        Assert.Equal(1, await _place.Site.Pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM order_requests"));
    }

    [Fact]
    public async Task A_guest_hears_what_sold_out_and_why_an_order_was_refused()
    {
        await using var phone = await OpenAsync(_place.One);
        await phone.PressAsync("Naan");
        await AddAsync(phone);
        await _place.Site.SendAsync(new ChangeAvailability(_place.Diner.Naan.ItemId, null, Availability.SoldOut));
        await HandoverSite.UntilAsync(async () => await _place.Site.Pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM sold_out") == 1, 8, "The cloud never heard it.");
        await phone.PressAsync("View order");
        await phone.PressAsync("Send order");
        await phone.SeesAsync("An item is no longer available.");
        await phone.SeesAsync("Remove it to continue.");
        await Assertions.Expect(phone.Page.GetByRole(AriaRole.Button, new() { Name = "Send order" })).ToBeDisabledAsync();
        await CheckAsync(phone, "guest-7-sold-out");
        await phone.PressAsync("Remove Naan");
        await Assertions.Expect(phone.Page.Locator(".guest-item", new() { HasText = "Naan" }).First).ToBeDisabledAsync();

        await phone.PressAsync("Chicken Karahi");
        await AddAsync(phone);
        await phone.PressAsync("View order");
        await phone.PressAsync("Send order");
        await phone.SeesAsync("Waiting for confirmation");
        await AnswerAsync(false, "The kitchen closes early today");
        await phone.SeesAsync("Declined");
        await Assertions.Expect(phone.Page.Locator(".guest-card.bad")).ToContainTextAsync("The kitchen closes early today");
        await CheckAsync(phone, "guest-8-refused");

        await phone.PressAsync("Add more items");
        await phone.PressAsync("Chicken Karahi");
        await AddAsync(phone);
        await phone.PressAsync("View order");
        await phone.PressAsync("Send order");
        await phone.PressAsync("Withdraw order");
        await phone.SeesAsync("Order withdrawn.");
        await Assertions.Expect(phone.Page.GetByText("Waiting for confirmation")).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task Guests_see_names_in_both_languages_and_find_a_dish_by_either_one()
    {
        _place.Site.Pair.Till.Site.Role = StaffRole.Owner;
        await _place.Site.SendAsync(new SaveMenuGroup(_place.Diner.Main with { SecondName = "کڑاہی", Color = GroupColor.Red }));
        await _place.Site.SendAsync(new SaveMenuGroup(_place.Diner.Bread with { SecondName = "روٹی", Color = GroupColor.Yellow }));
        await _place.Site.SendAsync(new SaveItem(_place.Diner.Karahi with { Attributes = new Dictionary<string, string> { [ItemAttributes.SecondName] = "چکن کڑاہی" } }));
        await HandoverSite.UntilAsync(async () => await _place.Site.Pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM items WHERE attributes_json LIKE '%second-name%'") == 1, 8, "The cloud never got it.");

        await using var phone = await OpenAsync(_place.One);
        await Assertions.Expect(phone.Page.Locator("h2.color-red")).ToContainTextAsync("کڑاہی");
        await CheckAsync(phone, "guest-12-names");
        await phone.PressExactlyAsync("اردو");
        await Assertions.Expect(phone.Page.Locator(".guest-item bdi").First).ToHaveTextAsync("چکن کڑاہی");
        await CheckAsync(phone, "guest-urdu-6-names");

        // The bar with the categories keeps its height, however long the menu is.
        Assert.True(await phone.Page.Locator(".guest-groups").EvaluateAsync<bool>("bar => bar.clientHeight >= 44 && bar.scrollHeight <= bar.clientHeight"));
        await phone.Page.Locator("input[type=search]").FillAsync("چکن");
        await Assertions.Expect(phone.Page.Locator(".guest-item")).ToHaveCountAsync(1);
    }

    [Fact]
    public async Task Guests_see_the_picture_and_the_words_of_a_dish()
    {
        await using var phone = await OpenAsync(_place.One);
        var picture = await phone.Page.EvaluateAsync<string>(
            """
            () => {
              const canvas = document.createElement("canvas");
              [canvas.width, canvas.height] = [640, 480];
              const paper = canvas.getContext("2d");
              paper.fillStyle = "#c4551d";
              paper.fillRect(0, 0, 640, 480);
              return canvas.toDataURL("image/jpeg").split(",")[1];
            }
            """);
        _place.Site.Pair.Till.Site.Role = StaffRole.Owner;
        await _place.Site.SendAsync(new DescribeItem(_place.Diner.Karahi.ItemId, "Cooked for you in 20 minutes"));
        await _place.Site.SendAsync(new ChangePicture(_place.Diner.Karahi.ItemId, picture));
        await HandoverSite.UntilAsync(async () => await _place.Site.Pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM item_descriptions WHERE picture_key IS NOT NULL AND description IS NOT NULL") == 1, 8, "The cloud never got it.");

        await phone.Page.ReloadAsync();
        var small = phone.Page.Locator(".guest-item img");
        await Assertions.Expect(small).ToHaveJSPropertyAsync("naturalWidth", 640);
        await phone.SeesAsync("Cooked for you in 20 minutes");
        await CheckAsync(phone, "guest-10-pictures");
        await phone.PressAsync("Chicken Karahi");
        await Assertions.Expect(phone.Page.Locator(".guest-item-large")).ToBeVisibleAsync();
        await CheckAsync(phone, "guest-11-picture");
        await phone.PressExactlyAsync("Menu");

        var asked = 0;
        await phone.Page.RouteAsync("**/v1/pictures/**", route =>
        {
            asked++;
            return route.AbortAsync();
        });
        await phone.Page.ReloadAsync();
        await phone.SeesAsync("Cooked for you in 20 minutes");

        // Nothing but the name and the price is left when a picture cannot be loaded.
        await Assertions.Expect(small).ToHaveCountAsync(0);
        Assert.Equal(1, asked);
    }

    [Fact]
    public async Task The_back_button_of_the_phone_leads_to_the_menu_where_the_guest_was()
    {
        await using var phone = await OpenAsync(_place.One);
        await phone.Page.EvaluateAsync("() => { document.querySelector('.guest-catalog').style.paddingBottom = '700px'; }");
        await phone.PressAsync("Chicken Karahi");
        await Assertions.Expect(phone.Page.Locator("h1", new() { HasText = "Chicken Karahi" })).ToBeVisibleAsync();
        await phone.Page.GoBackAsync();
        await phone.SeesAsync("Table 1");
        await phone.PressAsync("Naan");
        await AddAsync(phone);
        await phone.PressAsync("View order");
        await phone.PressExactlyAsync("One less");

        // The last thing is gone, so there is nothing more to see on that page.
        await Assertions.Expect(phone.Page.Locator(".guest-item").First).ToBeVisibleAsync();
        await phone.PressAsync("Naan");
        await AddAsync(phone);
        await phone.PressAsync("View order");
        await phone.PressAsync("Send order");
        await phone.SeesAsync("Waiting for confirmation");
        await phone.Page.GoBackAsync();
        await Assertions.Expect(phone.Page.Locator(".guest-item").First).ToBeVisibleAsync();
        await Assertions.Expect(phone.Page.GetByRole(AriaRole.Button, new() { Name = "View order" })).ToHaveCountAsync(0);
        await phone.SeesAsync("Waiting for confirmation");
    }

    [Fact]
    public async Task A_paused_table_says_so_and_the_staff_can_still_be_called()
    {
        var others = Enumerable.Range(0, 3).Select(_ => _place.Phone(_place.One)).ToArray();
        await using var phone = await OpenAsync(_place.One);
        await phone.PressAsync("Naan");
        await AddAsync(phone);
        foreach (var other in others) await other.OrderAsync(GuestPhone.Choice(_place.Diner.Naan, _place.Diner.Plain, 40));
        await phone.SeesAsync("Ordering from here is paused. Ask the staff.");
        await phone.PressAsync("View order");
        await Assertions.Expect(phone.Page.GetByRole(AriaRole.Button, new() { Name = "Send order" })).ToBeDisabledAsync();
        await CheckAsync(phone, "guest-13-paused");
        await phone.PressExactlyAsync("Menu");
        await phone.PressAsync("Orders and service");
        await phone.PressAsync("Call waiter");
        await phone.SeesAsync("Staff have been notified.");
        await CheckAsync(phone, "guest-14-paused-call");
        foreach (var other in others) other.Dispose();
    }

    [Fact]
    public async Task A_code_of_before_and_an_address_without_a_code_say_what_to_do()
    {
        await using var phone = await browser.OpenAsync(_place.Site.Cloud.Address, 360, 640);
        await phone.Page.GotoAsync(ScreenPages.GuestAddress);
        await phone.SeesAsync("Scan the QR code to order.");
        await phone.Page.GotoAsync($"{ScreenPages.GuestAddress}#{new string('A', 86)}");
        await phone.SeesAsync("This code is no longer valid.");
        await CheckAsync(phone, "guest-9-old-code");
    }

    [Fact]
    public async Task The_menu_shows_in_which_part_the_guest_is_and_how_many_of_a_dish_they_chose()
    {
        await using var phone = await OpenAsync(_place.One);
        var (current, chips) = (phone.Page.Locator(".guest-groups [aria-current]"), phone.Page.Locator(".guest-groups button"));
        var names = await chips.AllInnerTextsAsync();
        await Assertions.Expect(current).ToHaveTextAsync([names[0]]);

        // By pressing each name, also of the last part, which is too short to reach the top.
        foreach (var name in names)
        {
            await chips.Filter(new() { HasText = name }).ClickAsync();
            await Assertions.Expect(current).ToHaveTextAsync([name]);
            await Assertions.Expect(current).ToBeInViewportAsync(new() { Ratio = 1 });
        }

        // And by scrolling. This menu is short, so it gets room below it.
        await phone.Page.EvaluateAsync("() => { document.querySelector('.guest-catalog').style.paddingBottom = '700px'; }");
        await phone.Page.Mouse.MoveAsync(180, 300);
        await phone.Page.Mouse.WheelAsync(0, -5_000);
        await Assertions.Expect(current).ToHaveTextAsync([names[0]]);

        // After a push with the finger the page goes on by itself.
        foreach (var (to, name) in new[] { (5_000, names[^1]), (0, names[0]) })
        {
            await phone.Page.Locator(".page").EvaluateAsync("(page, to) => { page.scrollTop = to; }", to);
            await Assertions.Expect(current).ToHaveTextAsync([name]);
        }

        await phone.Page.EvaluateAsync("() => { document.querySelector('.guest-catalog').style.paddingBottom = ''; }");

        var naan = phone.Page.Locator(".guest-item", new() { HasText = "Naan" }).First;
        await Assertions.Expect(naan.Locator(".guest-count")).ToBeHiddenAsync();
        await naan.ClickAsync();
        await phone.PressExactlyAsync("One more");
        await AddAsync(phone);
        await Assertions.Expect(naan.Locator(".guest-count")).ToHaveTextAsync("2");
        await phone.PictureAsync("guest-7-chosen");
        await phone.PressAsync("View order");
        await phone.PressExactlyAsync("One less");
        await phone.PressExactlyAsync("Menu");
        await Assertions.Expect(naan.Locator(".guest-count")).ToHaveTextAsync("1");
        await phone.PressAsync("View order");
        await phone.PressExactlyAsync("One less");
        await Assertions.Expect(naan.Locator(".guest-count")).ToBeHiddenAsync();
    }

    private async Task<Tablet> OpenAsync(string code)
    {
        var phone = await browser.OpenAsync(_place.Site.Cloud.Address, 360, 640);
        await phone.Page.GotoAsync($"{ScreenPages.GuestAddress}#{code}");
        await phone.SeesAsync("Chicken Karahi");
        return phone;
    }

    private static Task AddAsync(Tablet phone) => phone.Page.Locator(".guest-item-head ~ footer .guest-go").ClickAsync();

    private async Task AnswerAsync(bool isAccepted, string? reason)
    {
        await HandoverSite.UntilAsync(async () => (await _place.Site.AskAsync(new ListRequests())).Any(r => r.IsAccepted is null), 8, "No order arrived.");
        await _place.Site.SendAsync(new AnswerRequest((await _place.Site.AskAsync(new ListRequests())).Single(r => r.IsAccepted is null).Content.OrderId, isAccepted, reason));
    }

    private static async Task CheckAsync(Tablet phone, string picture)
    {
        await phone.PictureAsync(picture);
        var text = await phone.Page.Locator("body").InnerTextAsync();
        Assert.False(EngineWords().IsMatch(text), text);
        await Readable.CheckAsync(phone, picture);
        Assert.False(await phone.Page.EvaluateAsync<bool>("() => [document.documentElement, ...document.querySelectorAll('.page, dialog')].some(e => e.scrollWidth > e.clientWidth)"), $"{picture} is wider than the phone.");
    }

    [GeneratedRegex(@"\b(operators?|stations?|contacts|variants?|fulfil\w*|spots?|undefined|null|NaN)\b", RegexOptions.IgnoreCase)]
    private static partial Regex EngineWords();

    [GeneratedRegex(@"\{\w+\}")]
    private static partial Regex Placeholder();
}
