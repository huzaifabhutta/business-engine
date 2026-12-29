using System.Text.RegularExpressions;
using App.Cloud.Tests.Requests;
using App.Screens;
using App.Screens.Tests;
using Engine.Contracts.Calls;
using Engine.Contracts.Items;
using Engine.Contracts.Orders;
using Engine.Contracts.Security;
using Engine.Runtime.Items.Presentation;
using Engine.Storage.Tests;
using Microsoft.Playwright;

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
        var (loaded, addresses) = (0, new List<string>());
        phone.Page.Response += async (_, answer) =>
        {
            addresses.Add(answer.Url);
            if (answer.Status == 200) Interlocked.Add(ref loaded, (await answer.BodyAsync()).Length);
        };
        await phone.Page.GotoAsync($"{ScreenPages.GuestAddress}#{_place.One}");
        await phone.SeesAsync("Table 1");
        await phone.SeesAsync("from Rs 950");
        await CheckAsync(phone, "guest-1-menu");

        await phone.PressAsync("Chicken Karahi");
        await phone.Page.Locator("dialog .segments label", new() { HasText = "Full" }).ClickAsync();
        await phone.Page.GetByLabel("Butter").CheckAsync();
        await phone.FillAsync("A wish for the kitchen", "Less oil");
        await phone.PressExactlyAsync("One more");
        await CheckAsync(phone, "guest-2-dish");
        await phone.Page.Locator("dialog .main").ClickAsync();
        await phone.SeesAsync("It is not sent yet.");
        await phone.PressAsync("Naan");
        await phone.Page.Locator("dialog .main").ClickAsync();

        // Nothing is lost when the page was closed before it was sent.
        await phone.Page.ReloadAsync();
        await phone.PressAsync("Look at your order");
        await phone.SeesAsync("Chicken Karahi, Full, Butter");
        await phone.SeesAsync("Less oil");
        await CheckAsync(phone, "guest-3-order");
        await phone.PressAsync("Send order");
        await phone.SeesAsync("A member of staff will confirm it.");
        await phone.SeesAsync("Waiting for the staff");
        await CheckAsync(phone, "guest-4-waiting");

        await AnswerAsync(true, null);
        await phone.SeesAsync("Being prepared");
        await phone.SeesAsync("Everybody at your table");
        await CheckAsync(phone, "guest-5-accepted");

        await phone.PressExactlyAsync("Call");
        await phone.PressAsync("Ask for the bill");
        await phone.SeesAsync("The staff can see it.");
        await Assertions.Expect(phone.Page.GetByRole(AriaRole.Button, new() { Name = "Ask for the bill" })).ToBeDisabledAsync();
        await CheckAsync(phone, "guest-6-call");
        await HandoverSite.UntilAsync(async () => (await _place.Site.AskAsync(new ListCalls())).Count == 1, 8, "It never arrived.");
        await _place.Site.SendAsync(new EndCall((await _place.Site.AskAsync(new ListCalls()))[0].CallId));
        await phone.SeesAsync("Somebody is coming.");
        await Assertions.Expect(phone.Page.GetByRole(AriaRole.Button, new() { Name = "Ask for the bill" })).ToBeEnabledAsync();

        Assert.InRange(loaded, 10_000, MostBytes);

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
        await Assertions.Expect(phone.Page.Locator("dialog .main")).ToBeInViewportAsync(new() { Ratio = 1 });
        await phone.PressAsync("شامل کریں");
        await phone.PressAsync("آرڈر دیکھیں");
        await CheckAsync(phone, "guest-urdu-3-order");
        await phone.PressAsync("آرڈر بھیجیں");
        await phone.SeesAsync("عملے کا انتظار");
        await CheckAsync(phone, "guest-urdu-4-waiting");
        await phone.PressExactlyAsync("بلائیں");
        await phone.PressAsync("ویٹر کو بلائیں");
        await phone.SeesAsync("عملہ دیکھ رہا ہے");
        await CheckAsync(phone, "guest-urdu-5-call");
        await phone.Page.ReloadAsync();
        await phone.SeesAsync("مینو");

        var words = await phone.Page.EvaluateAsync<Dictionary<string, string[]>>("async () => (await import('/screens/guest/words.js')).allWords()");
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
        await phone.Page.Locator("dialog .main").ClickAsync();
        await phone.PressAsync("Look at your order");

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
        await phone.SeesAsync("Your order is sent again by itself.");
        await phone.SeesAsync("Sending your order");
        await phone.SeesAsync("A member of staff will confirm it.");
        await Assertions.Expect(phone.Page.Locator(".guest-card")).ToHaveCountAsync(1);
        Assert.Equal(1, await _place.Site.Pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM order_requests"));
    }

    [Fact]
    public async Task A_guest_hears_what_sold_out_and_why_an_order_was_refused()
    {
        await using var phone = await OpenAsync(_place.One);
        await phone.PressAsync("Naan");
        await phone.Page.Locator("dialog .main").ClickAsync();
        await _place.Site.SendAsync(new ChangeAvailability(_place.Diner.Naan.ItemId, null, Availability.SoldOut));
        await HandoverSite.UntilAsync(async () => await _place.Site.Pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM sold_out") == 1, 8, "The cloud never heard it.");
        await phone.PressAsync("Look at your order");
        await phone.PressAsync("Send order");
        await phone.SeesAsync("Something has just sold out.");
        await Assertions.Expect(phone.Page.GetByRole(AriaRole.Button, new() { Name = "Naan" }).First).ToBeDisabledAsync();

        await phone.PressAsync("Look at your order");
        await phone.SeesAsync("Please remove it.");
        await Assertions.Expect(phone.Page.GetByRole(AriaRole.Button, new() { Name = "Send order" })).ToBeDisabledAsync();
        await CheckAsync(phone, "guest-7-sold-out");
        await phone.PressAsync("Remove Naan");
        await Assertions.Expect(phone.Page.Locator("dialog")).ToHaveCountAsync(0);

        await phone.PressAsync("Chicken Karahi");
        await phone.Page.Locator("dialog .main").ClickAsync();
        await phone.PressAsync("Look at your order");
        await phone.PressAsync("Send order");
        await phone.SeesAsync("Waiting for the staff");
        await AnswerAsync(false, "The kitchen closes early today");
        await phone.SeesAsync("Not accepted");
        await Assertions.Expect(phone.Page.Locator(".guest-card.bad")).ToContainTextAsync("The kitchen closes early today");
        await CheckAsync(phone, "guest-8-refused");

        await phone.PressExactlyAsync("Menu");
        await phone.PressAsync("Chicken Karahi");
        await phone.Page.Locator("dialog .main").ClickAsync();
        await phone.PressAsync("Look at your order");
        await phone.PressAsync("Send order");
        await phone.PressAsync("Take it back");
        await phone.SeesAsync("Your order was taken back.");
        await Assertions.Expect(phone.Page.GetByText("Waiting for the staff")).ToHaveCountAsync(0);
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
        var small = phone.Page.Locator(".guest-dish img");
        await Assertions.Expect(small).ToHaveJSPropertyAsync("naturalWidth", 640);
        await phone.SeesAsync("Cooked for you in 20 minutes");
        await CheckAsync(phone, "guest-10-pictures");
        await phone.PressAsync("Chicken Karahi");
        await Assertions.Expect(phone.Page.Locator("dialog img")).ToBeVisibleAsync();
        await CheckAsync(phone, "guest-11-picture");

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
    public async Task A_code_of_before_and_an_address_without_a_code_say_what_to_do()
    {
        await using var phone = await browser.OpenAsync(_place.Site.Cloud.Address, 360, 640);
        await phone.Page.GotoAsync(ScreenPages.GuestAddress);
        await phone.SeesAsync("Please scan the code on your table.");
        await phone.Page.GotoAsync($"{ScreenPages.GuestAddress}#{new string('A', 86)}");
        await phone.SeesAsync("This code is not in use any more.");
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
        await phone.Page.EvaluateAsync("() => { document.querySelector('.guest-menu').style.paddingBottom = '700px'; }");
        await phone.Page.Mouse.MoveAsync(180, 300);
        await phone.Page.Mouse.WheelAsync(0, -5_000);
        await Assertions.Expect(current).ToHaveTextAsync([names[0]]);

        // After a push with the finger the page goes on by itself.
        foreach (var (to, name) in new[] { (5_000, names[^1]), (0, names[0]) })
        {
            await phone.Page.Locator(".page").EvaluateAsync("(page, to) => { page.scrollTop = to; }", to);
            await Assertions.Expect(current).ToHaveTextAsync([name]);
        }

        await phone.Page.EvaluateAsync("() => { document.querySelector('.guest-menu').style.paddingBottom = ''; }");

        var naan = phone.Page.Locator(".guest-dish", new() { HasText = "Naan" }).First;
        await Assertions.Expect(naan.Locator(".guest-count")).ToBeHiddenAsync();
        await naan.ClickAsync();
        await phone.PressExactlyAsync("One more");
        await phone.Page.Locator("dialog .main").ClickAsync();
        await Assertions.Expect(naan.Locator(".guest-count")).ToHaveTextAsync("2");
        await phone.PictureAsync("guest-7-chosen");
        await phone.PressAsync("Look at your order");
        await phone.PressExactlyAsync("One less");
        await Assertions.Expect(naan.Locator(".guest-count")).ToHaveTextAsync("1");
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

    [GeneratedRegex(@"\b(items?|operators?|stations?|contacts?|variants?|fulfil\w*|spots?|requests?|undefined|null|NaN)\b", RegexOptions.IgnoreCase)]
    private static partial Regex EngineWords();

    [GeneratedRegex(@"\{\w+\}")]
    private static partial Regex Placeholder();
}
