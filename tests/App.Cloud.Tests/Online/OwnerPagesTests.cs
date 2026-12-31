using System.Text.RegularExpressions;
using App.Cloud.Online;
using App.Screens.Tests;
using Engine.Contracts.Security;
using Engine.Runtime.Online;
using Engine.Runtime.Security;
using Engine.Storage.Tests;
using Engine.Storage.Tests.Findings;
using Engine.Storage.Tests.Sync;
using Microsoft.Playwright;
using Modules.SelfOrdering;

namespace App.Cloud.Tests.Online;

/// <summary>Everything happens on a phone that is 390 points wide.</summary>
[Trait("Speed", "Slow")]
public sealed partial class OwnerPagesTests(PostgresServer server, Browser browser)
{
    private const string Name = "ayesha@example.com";

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task An_owner_joins_reads_the_day_and_opens_a_receipt()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        await MixedWork.DoAsync(cloud.Pair.Till);
        await cloud.Pair.SendAllAsync();
        await using var phone = await JoinAsync(cloud);
        await phone.GoToAsync("End of day");

        var card = phone.Page.Locator(".night");
        await Assertions.Expect(card).ToContainTextAsync("Final");
        await Assertions.Expect(card).ToContainTextAsync("short");
        await Assertions.Expect(card).ToContainTextAsync("Receipt reprint");
        await CheckAsync(phone, "owner-1-day");
        await phone.PressAsync("Reports of this day");
        await Assertions.Expect(phone.Page.Locator("h1", new() { HasText = "Sales summary" })).ToBeVisibleAsync();
        await CheckAsync(phone, "owner-2-report");
        await phone.GoToAsync("Insights");
        await phone.SeesAsync("Too few sales for a comparison with the previous period.");
        await CheckAsync(phone, "owner-2-findings");

        await phone.GoToAsync("Orders");
        await phone.Page.Locator(".bill").Last.ClickAsync();
        await phone.PressAsync("Reprint receipt");
        await Assertions.Expect(phone.Page.Locator(".receipt")).ToContainTextAsync("DUPLICATE");
        await CheckAsync(phone, "owner-3-receipt");
        Assert.Equal(1, await cloud.Pair.Cloud.ReadAsync<int>("SELECT COUNT(*) FROM online_receipts"));

        // The link is used up, and is not in the history of the phone.
        Assert.DoesNotContain("join", await phone.Page.EvaluateAsync<string>("() => location.href"), StringComparison.Ordinal);
        await phone.PressAsync("Sign out");
        await phone.SeesAsync("Sign in to your business");
        await SignInAsync(cloud, phone, "a wrong password");
        await phone.SeesAsync("Incorrect sign-in details.");
        await SignInAsync(cloud, phone, OnlineBrowser.Password);
        await phone.GoToAsync("End of day");
        await Assertions.Expect(card).ToContainTextAsync("Final");
    }

    [Fact]
    public async Task An_owner_changes_a_price_and_the_staff_and_the_site_gets_both()
    {
        await using var cloud = await OnlineCloud.StartAsync(server, prepare: MixedWork.DineAsync);
        await using var phone = await JoinAsync(cloud);

        await phone.GoToAsync("Menu");
        await phone.PressAsync("Chicken Karahi");
        await phone.FillAsync("Price", "1,175");
        await CheckAsync(phone, "owner-4-price");
        await phone.PressExactlyAsync("Save");
        await Assertions.Expect(phone.Page.Locator(".page")).ToContainTextAsync("Rs 1,175");
        await CheckAsync(phone, "owner-5-menu");
        await phone.GoToAsync("Floor plan");
        await phone.SeesAsync("Hall");
        await CheckAsync(phone, "owner-6-plan");

        await phone.OpenSetupAsync("Employees");
        await phone.PressAsync("Add employee");
        await phone.FillAsync("Name", "Zara");
        await phone.ChooseAsync("Manager");
        await phone.PressExactlyAsync("Save");
        await Assertions.Expect(phone.Page.Locator(".row", new() { HasText = "Zara" })).ToContainTextAsync("Manager");
        await CheckAsync(phone, "owner-7-staff");
        await phone.PressAsync("Edit: Sana");
        await phone.PressAsync("Remove employee");
        await phone.PressAsync("Remove employee");
        await Assertions.Expect(phone.Page.Locator(".row", new() { HasText = "Sana" })).ToHaveCountAsync(0);

        await cloud.Pair.DownloadAsync();
        Assert.Equal(1, await cloud.Pair.Till.Site.Raw.ReadAsync<int>("SELECT COUNT(*) FROM restaurant_sizes WHERE price_paisa = 117500"));
        var staff = await cloud.Pair.Till.ReadAsync(t => t.Settings.FindLatestAsync(Cancel));
        Assert.Contains(staff!.Staff, s => s is { Name: "Zara", Role: StaffRole.Manager });
        Assert.DoesNotContain(staff.Staff, s => s.Name == "Sana");
    }

    [Fact]
    public async Task An_owner_lets_support_look_sees_the_visit_and_ends_it()
    {
        await using var cloud = await OnlineCloud.StartAsync(server, SupportMember.Read($"Bilal={LongSecret.Hash(new SecretText("key-of-bilal"))}"));
        await cloud.Pair.SendAllAsync();
        await using var phone = await JoinAsync(cloud);
        await phone.GoToAsync("Access");
        await phone.PressAsync("Allow access for 24 hours");
        var code = await phone.Page.Locator(".support-code").InnerTextAsync();
        await CheckAsync(phone, "owner-8-support-code");
        await phone.Page.Keyboard.PressAsync("Escape");

        await using var support = await browser.OpenAsync(cloud.Node.Address);
        await support.Page.GotoAsync("/#/support");
        await support.FillAsync("Support key", "key-of-bilal");
        await support.FillAsync("Owner code", code);
        await support.FillAsync("Reason", "The tax looks wrong");
        await support.PressAsync("Sign in");
        await support.SeesAsync("Support access. View only.");
        await Assertions.Expect(support.Page.GetByRole(AriaRole.Link, new() { Name = "Access" })).ToHaveCountAsync(0);
        await support.OpenSetupAsync("Employees");
        await support.PressAsync("Add employee");
        await support.FillAsync("Name", "Stranger");
        await support.PressExactlyAsync("Save");
        await support.SeesAsync("Support access is view only.");
        await support.PictureAsync("owner-9-visitor");

        await phone.Page.ReloadAsync();
        await phone.SeesAsync("Bilal");
        await phone.SeesAsync("The tax looks wrong");
        await phone.PressAsync("End access");
        await phone.SeesAsync("Support access ended");
        await CheckAsync(phone, "owner-10-access");
        await support.Page.ReloadAsync();
        await support.SeesAsync("Sign in to your business");
    }

    [Fact]
    public async Task An_owner_starts_orders_by_phone_and_prints_the_codes_from_anywhere()
    {
        await using var cloud = await OnlineCloud.StartAsync(server, null, MixedWork.DineAsync, new SelfOrderingModule());
        await using var phone = await JoinAsync(cloud);
        await phone.GoToAsync("Floor plan");
        await phone.PressAsync("Table QR codes");
        await phone.PressAsync("Disable guest ordering");
        await phone.Page.Locator("dialog .danger").ClickAsync();
        await phone.PressAsync("Enable guest ordering");
        await phone.PressAsync("Print all codes");
        var card = phone.Page.Locator(".code-card");
        await Assertions.Expect(card).ToHaveCountAsync(1);
        await CheckAsync(phone, "owner-12-codes");

        await using var guest = await browser.OpenAsync(cloud.Node.Address, 360, 640);
        await guest.Page.GotoAsync((await card.Locator("svg").GetAttributeAsync("aria-label"))!);
        await guest.SeesAsync("Chicken Karahi");
    }

    [Fact]
    public async Task With_several_sites_each_card_says_whether_its_figures_are_final()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        await cloud.AddSiteAsync(cloud.Pair.Sender.BusinessId, "Second branch");
        await TestCloud.SellAsync(cloud.Pair);
        await cloud.Pair.SendAllAsync();
        await using var phone = await JoinAsync(cloud);
        await phone.GoToAsync("End of day");

        await phone.SeesAsync("All branches");
        await phone.SeesAsync("Not final: 2");
        await phone.SeesAsync("Not connected");
        await phone.SeesAsync("Day open");

        // And why, and since when.
        await phone.SeesAsync("No data has been received from this branch.");
        await phone.SeesAsync("They change until the day is closed.");
        await Assertions.Expect(phone.Page.Locator(".night .warning small")).ToContainTextAsync("Last contact: 28-12-2026 15:00");
        await CheckAsync(phone, "owner-11-two-sites");

        await phone.GoToAsync("Orders");
        await Assertions.Expect(phone.Page.Locator(".bill")).ToHaveCountAsync(1);
        await phone.Page.Locator("header select").SelectOptionAsync("Second branch");
        await phone.SeesAsync("No paid orders on this day.");
    }

    [Fact]
    public async Task The_daily_summary_says_how_the_last_week_went_at_each_site()
    {
        await using var cloud = await OnlineCloud.StartAsync(server, prepare: async till =>
        {
            var weeks = new SoldWeeks(till);
            await weeks.SellAsync(SoldWeeks.Last.AddDays(-13), SoldWeeks.Last.AddDays(-7), till.Large, 15, 13);
            await weeks.SellAsync(SoldWeeks.Last.AddDays(-6), SoldWeeks.Last, till.Large, 30, 13);
        });
        await cloud.AddSiteAsync(cloud.Pair.Sender.BusinessId, "Second branch");
        await using var phone = await JoinAsync(cloud);
        await phone.GoToAsync("End of day");

        // Nothing has ever arrived from the second one, and its card says so.
        var week = phone.Page.Locator(".last-week");
        await Assertions.Expect(week).ToHaveCountAsync(1);
        await Assertions.Expect(week).ToContainTextAsync(Period("21-12-2026", "27-12-2026"));
        await Assertions.Expect(week.Locator(".week-total")).ToHaveTextAsync("Rs 12,180");
        await Assertions.Expect(week.Locator(".tone-good a")).ToContainTextAsync("Total sales increased");
        await Assertions.Expect(week.Locator(".warning")).ToHaveCountAsync(0);
        await CheckAsync(phone, "owner-12-last-week");

        // The sentence opens the report of its own site, also while another one is chosen.
        await phone.Page.Locator("header select").SelectOptionAsync("Second branch");
        await week.Locator(".findings a").First.ClickAsync();
        await Assertions.Expect(phone.Page.Locator(".report-lead")).ToContainTextAsync("Rs 12,180");
        Assert.EndsWith("#/reports/SalesSummary/2026-12-21/2026-12-27", phone.Page.Url, StringComparison.Ordinal);
        await phone.GoToAsync("End of day");
        await phone.PressAsync("View insights");
        await Assertions.Expect(phone.Page.Locator(".insights-lead")).ToContainTextAsync(Period("21-12-2026", "27-12-2026")["From ".Length..]);

        // Another day is about that day alone.
        await phone.GoToAsync("End of day");
        await Assertions.Expect(week).ToHaveCountAsync(1);
        await phone.PressAsync("Previous day");
        await Assertions.Expect(phone.Page.Locator(".night")).ToHaveCountAsync(3);
        await Assertions.Expect(week).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task The_last_week_says_if_not_all_its_days_have_arrived()
    {
        await using var cloud = await OnlineCloud.StartAsync(server, prepare: MixedWork.DineAsync);
        cloud.Time.Now += TimeSpan.FromDays(7);
        await using var phone = await JoinAsync(cloud);
        await phone.GoToAsync("End of day");
        var week = phone.Page.Locator(".last-week");
        await Assertions.Expect(week).ToContainTextAsync(Period("28-12-2026", "03-01-2027"));
        await Assertions.Expect(week.Locator(".warning")).ToHaveTextAsync("Some sales of this period have not been received yet.");
        await CheckAsync(phone, "owner-13-week-missing");
    }

    [Fact]
    public async Task Every_page_can_be_read_in_urdu_from_right_to_left()
    {
        await using var cloud = await OnlineCloud.StartAsync(server, prepare: async till =>
        {
            await MixedWork.DineAsync(till);
            await MixedWork.DoAsync(till);
        });
        await using var phone = await JoinAsync(cloud, isUrdu: true);
        await Assertions.Expect(phone.Page.Locator("html")).ToHaveAttributeAsync("dir", "rtl");
        await phone.GoToAsync("دن کا اختتام");
        await phone.SeesAsync("حتمی");
        foreach (var (tab, picture) in new[] { ("دن کا اختتام", "day"), ("تجزیہ", "findings"), ("رپورٹیں", "reports"), ("آرڈر", "bills"), ("مینو", "menu"), ("فلور پلان", "plan"), ("ادائیگیاں", "money"), ("رسائی", "access") })
        {
            await phone.GoToAsync(tab);
            await CheckAsync(phone, $"owner-urdu-{picture}");
        }

        await phone.GoToAsync("ترتیبات");
        await phone.Page.Locator(".tabs a[href='#/staff']").ClickAsync();
        await phone.SeesAsync("ملازمین");
        await CheckAsync(phone, "owner-urdu-staff");

        var words = await phone.Page.EvaluateAsync<Dictionary<string, string[]>>("async () => (await import('/screens/shared/words.js')).allWords()");
        Assert.Contains("night:Silent", words);
        foreach (var state in Enum.GetNames<NightState>().Where(n => n != "Complete")) Assert.Contains($"night:{state}-explain", words);
        Assert.All(words.Where(w => w.Key != "language" && !w.Key.StartsWith("role.Operator", StringComparison.Ordinal)), word =>
        {
            Assert.Equal(2, word.Value.Length);
            Assert.Matches(@"\p{IsArabic}", word.Value[1]);
            Assert.False(EngineWords().IsMatch(Placeholder().Replace(word.Value[0], string.Empty)), word.Value[0]);
            Assert.Equal(Placeholder().Matches(word.Value[0]).Select(m => m.Value).Order(), Placeholder().Matches(word.Value[1]).Select(m => m.Value).Order());
        });
    }

    private async Task<Tablet> JoinAsync(OnlineCloud cloud, bool isUrdu = false)
    {
        var phone = await browser.OpenAsync(cloud.Node.Address, 390, 844);
        await phone.Page.GotoAsync(await cloud.InviteAsync(cloud.Pair.Sender.BusinessId, cloud.Pair.Sender.SiteId));
        await phone.SeesAsync("Welcome, Ayesha");
        await CheckAsync(phone, "owner-0-join");
        if (isUrdu)
        {
            await phone.PressExactlyAsync("اردو");
            await phone.SeesAsync("خوش آمدید");
            await CheckAsync(phone, "owner-urdu-join");
        }

        await FillInJoinAsync(cloud, phone);
        return phone;
    }

    private async Task FillInJoinAsync(OnlineCloud cloud, Tablet phone)
    {
        _secret = (await phone.Page.Locator(".secret").InnerTextAsync()).Replace(" ", string.Empty, StringComparison.Ordinal);
        Assert.Contains(_secret, await phone.Page.Locator(".as-button").GetAttributeAsync("href"), StringComparison.Ordinal);
        await phone.Page.Locator("[autocomplete=username]").FillAsync(Name);
        await phone.Page.Locator("[autocomplete=new-password]").FillAsync(OnlineBrowser.Password);
        await phone.Page.Locator("[autocomplete=one-time-code]").FillAsync(NextStep(cloud));
        await phone.Page.Locator("form .main").ClickAsync();
        await Assertions.Expect(phone.Page.Locator("header nav")).ToBeVisibleAsync();
    }

    private async Task SignInAsync(OnlineCloud cloud, Tablet phone, string password)
    {
        await phone.Page.Locator("[autocomplete=username]").FillAsync(Name);
        await phone.Page.Locator("[autocomplete=current-password]").FillAsync(password);
        await phone.Page.Locator("[autocomplete=one-time-code]").FillAsync(NextStep(cloud));
        await phone.Page.Locator("form .main").ClickAsync();
    }

    private string _secret = string.Empty;

    private string NextStep(OnlineCloud cloud)
    {
        cloud.Time.Now += TimeSpan.FromSeconds(30);
        return SecondStep.Show(new SecretText(_secret), cloud.Time.Now);
    }

    // Marks around a date keep it readable in Urdu.
    private static string Period(string from, string to) => $"From \u2068{from}\u2069 to \u2068{to}\u2069";

    private static async Task CheckAsync(Tablet phone, string picture)
    {
        await phone.PictureAsync(picture);
        await Readable.CheckAsync(phone, picture);
        var text = (await phone.Page.Locator("body").InnerTextAsync()).Replace("Main site", string.Empty, StringComparison.Ordinal);
        Assert.False(EngineWords().IsMatch(text), text);
        Assert.False(await phone.Page.EvaluateAsync<bool>("() => [document.documentElement, ...document.querySelectorAll('.page')].some(e => e.scrollWidth > e.clientWidth)"), $"{picture} is wider than the phone.");
    }

    [GeneratedRegex(@"\b(operators?|contacts|variants?|fulfil\w*|stock tags?|sites?|undefined|null|NaN)\b", RegexOptions.IgnoreCase)]
    private static partial Regex EngineWords();

    [GeneratedRegex(@"\{[\w-]+\}")]
    private static partial Regex Placeholder();
}
