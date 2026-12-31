using App.Screens.Tests;
using Engine.Contracts.Security;
using Engine.Storage.Tests.Findings;
using Engine.Storage.Tests.Sync;
using Microsoft.Playwright;
using Modules.SelfOrdering;

namespace App.Cloud.Tests.Online;

public sealed partial class OwnerPagesTests
{
    [Fact]
    public async Task The_back_office_has_the_same_pages_over_the_internet_except_what_belongs_to_the_computer_of_the_branch()
    {
        await using var place = await Guests.GuestPlace.OpenAsync(server);
        await using var tablet = await place.SignInAsync(browser, "Ayesha", StaffRole.Owner);
        await tablet.GoToAsync("Dashboard");
        var atTheSite = await PagesAsync(tablet);
        await using var cloud = await OnlineCloud.StartAsync(server, null, MixedWork.DineAsync, new SelfOrderingModule());
        await using var phone = await JoinAsync(cloud);
        var online = await PagesAsync(phone);

        // The devices of a branch are connected and approved there.
        Assert.Equal(["#/settings"], atTheSite.Except(online).Order());
        Assert.Equal(["#/access", "#/alerts", "#/money", "#/night"], online.Except(atTheSite).Order());
        Assert.Equal(atTheSite.Intersect(online), online.Intersect(atTheSite));
    }

    [Fact]
    public async Task An_owner_reads_the_dashboard_customers_and_the_activity_log_and_is_offered_nothing_that_only_a_branch_can_do()
    {
        await using var cloud = await OnlineCloud.StartAsync(server, prepare: async till =>
        {
            await MixedWork.DineAsync(till);
            await MixedWork.DoAsync(till);
        });
        await using var phone = await JoinAsync(cloud);
        await phone.GoToAsync("Today");
        await Assertions.Expect(phone.Page.Locator(".key-figures a")).ToHaveCountAsync(4);
        await Assertions.Expect(phone.Page.Locator(".attention")).ToBeVisibleAsync();
        await CheckAsync(phone, "owner-20-dashboard");

        await phone.GoToAsync("Customers");
        await phone.Page.Locator(".customers tbody button").First.ClickAsync();
        await Assertions.Expect(phone.Page.Locator(".account tbody tr").First).ToBeVisibleAsync();
        await CheckAsync(phone, "owner-21-customer");
        foreach (var name in new[] { "Edit", "Receive payment", "Print slip" })
            await Assertions.Expect(phone.Page.Locator(".page").GetByRole(AriaRole.Button, new() { Name = name })).ToHaveCountAsync(0);

        await phone.GoToAsync("Activity log");

        // The day of this work is closed, and nothing has happened on the next one.
        await phone.PressExactlyAsync("Last 7 days");
        await Assertions.Expect(phone.Page.Locator(".activity tbody tr, .activity .row, .entries li").First).ToBeVisibleAsync();
        await CheckAsync(phone, "owner-22-activity");
    }

    [Fact]
    public async Task An_owner_changes_how_receipts_look_from_anywhere_and_sees_it_before()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        await using var phone = await JoinAsync(cloud);
        await phone.OpenSetupAsync("Business profile");
        var sample = phone.Page.Locator(".paper-place .receipt");
        await Assertions.Expect(sample.Locator(".receipt-total")).ToBeVisibleAsync();
        await phone.Page.Locator("[name=closingLine]").FillAsync("Eid Mubarak");
        await Assertions.Expect(sample.Locator(".receipt-closing")).ToHaveTextAsync("Eid Mubarak");
        await CheckAsync(phone, "owner-23-receipt-look");
        await phone.Page.Locator(".receipt-look form .main").ClickAsync();
        await phone.SeesAsync("Saved");
        await cloud.Pair.DownloadAsync();
        var settings = await cloud.Pair.Till.ReadAsync(t => t.Settings.FindLatestAsync(Cancel));
        Assert.Equal("Eid Mubarak", settings!.Receipt?.ClosingLine);
    }

    [Fact]
    public async Task The_pages_follow_a_module_that_another_owner_switches_off()
    {
        await using var cloud = await OnlineCloud.StartAsync(server, null, null, new SelfOrderingModule());
        await using var phone = await JoinAsync(cloud);
        var plan = phone.Page.Locator("header nav a[href='#/plan']");
        await Assertions.Expect(plan).ToHaveCountAsync(1);

        // The change was made elsewhere, so this phone finds out when somebody looks at it again.
        using (var other = cloud.Open())
        {
            Assert.True(await SignInElsewhereAsync(cloud, other));
            await other.DoAsync("SwitchPart", new { part = "restaurant.tables", isOn = false });
        }

        await phone.Page.EvaluateAsync("() => document.dispatchEvent(new Event('visibilitychange'))");
        await Assertions.Expect(plan).ToHaveCountAsync(0);

        // And a change of its own is there at once.
        await phone.OpenSetupAsync("Modules");
        await phone.Page.Locator("[data-part='restaurant.tables'] [role=switch]").ClickAsync();
        await Assertions.Expect(plan).ToHaveCountAsync(1);
    }

    [Fact]
    public async Task Every_page_says_since_when_the_branch_is_not_connected_and_shows_what_arrives_afterwards()
    {
        await using var cloud = await OnlineCloud.StartAsync(server);
        await SyncSenderTests.SellAsync(cloud.Pair);
        await SendNowAsync(cloud);
        await using var phone = await JoinAsync(cloud);
        await phone.GoToAsync("Orders");
        var (sales, notice) = (phone.Page.Locator(".bill"), phone.Page.Locator(".last-contact"));
        await Assertions.Expect(sales).ToHaveCountAsync(1);
        await Assertions.Expect(notice).ToHaveCountAsync(0);

        await ArrivedAsync(cloud, "2026-12-28T07:00:00.0000000Z");
        await SyncSenderTests.SellAsync(cloud.Pair);
        await LookAgainAsync(phone);
        await Assertions.Expect(notice).ToContainTextAsync("Last contact: 28-12-2026 12:00");
        await Assertions.Expect(sales).ToHaveCountAsync(1);
        await CheckAsync(phone, "owner-24-not-connected");

        await SendNowAsync(cloud);
        await LookAgainAsync(phone);
        await Assertions.Expect(sales).ToHaveCountAsync(2);
        await Assertions.Expect(notice).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task An_owner_of_several_branches_compares_them_sees_how_old_each_figure_is_and_opens_one()
    {
        await using var cloud = await OnlineCloud.StartAsync(server, prepare: async till =>
        {
            var weeks = new SoldWeeks(till);
            await weeks.SellAsync(SoldWeeks.Last.AddDays(-6), SoldWeeks.Last.AddDays(-6), till.Large, 4, 13);
            await weeks.SellAsync(SoldWeeks.Last.AddDays(1), SoldWeeks.Last.AddDays(1), till.Large, 6, 14);
        });
        await cloud.AddSiteAsync(cloud.Pair.Sender.BusinessId, "Second branch");
        await using var phone = await JoinAsync(cloud);
        await phone.GoToAsync("Branches");

        // Six pieces after four, one week before until the same time.
        var branches = phone.Page.Locator(".branches li button");
        await Assertions.Expect(branches).ToHaveCountAsync(2);
        await Assertions.Expect(branches.First).ToContainTextAsync("Main site");
        await Assertions.Expect(branches.First).ToContainTextAsync("+50.0%");
        await Assertions.Expect(branches.First).ToContainTextAsync("Last contact: 28-12-2026 15:00");
        await Assertions.Expect(branches.Last).ToContainTextAsync("Rs 0");
        await Assertions.Expect(branches.Last).ToContainTextAsync("Not connected");
        await Readable.CheckBothAsync(phone, "branches", "owner-25-branches");

        // The day before is one step away, and Monday a week ago had four sales.
        await phone.Page.Locator(".day-choice button").First.ClickAsync();
        await Assertions.Expect(branches.First).ToContainTextAsync("Orders 0");

        await phone.GoToAsync("Branches");
        await branches.Last.ClickAsync();
        await Assertions.Expect(phone.Page.Locator("header select option:checked")).ToHaveTextAsync("Second branch");
        await phone.SeesAsync("Dashboard");
    }

    /// <summary>The page takes its own clock for "now", and the test moves only that of the server.</summary>
    private static async Task SendNowAsync(OnlineCloud cloud)
    {
        await cloud.Pair.SendAllAsync();
        await ArrivedAsync(cloud, $"{DateTime.UtcNow:yyyy-MM-ddTHH:mm:ss}.0000000Z");
    }

    private static Task ArrivedAsync(OnlineCloud cloud, string time) => cloud.Pair.Cloud.TamperAsync("sync_sites", $"UPDATE sync_sites SET received_at = '{time}'");

    private static async Task LookAgainAsync(Tablet phone) => await phone.Page.EvaluateAsync("() => document.dispatchEvent(new Event('visibilitychange'))");

    /// <summary>The same owner in another browser.</summary>
    private Task<bool> SignInElsewhereAsync(OnlineCloud cloud, OnlineBrowser other) => other.SignInAsync(Name, OnlineBrowser.Password, NextStep(cloud));

    private static async Task<string[]> PagesAsync(Tablet tablet)
    {
        await Assertions.Expect(tablet.Page.Locator("header nav a").First).ToBeAttachedAsync();
        var pages = await tablet.Page.Locator("header nav > a").EvaluateAllAsync<string[]>("all => all.map(a => a.getAttribute('href'))");
        await tablet.GoToAsync("Settings");
        await Assertions.Expect(tablet.Page.Locator(".tabs a").First).ToBeVisibleAsync();
        return [.. pages, .. await tablet.Page.Locator(".tabs a").EvaluateAllAsync<string[]>("all => all.map(a => a.getAttribute('href'))")];
    }
}
