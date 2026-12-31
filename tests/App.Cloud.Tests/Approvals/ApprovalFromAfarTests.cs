using App.Cloud.Tests.Guests;
using App.Cloud.Tests.Online;
using App.Screens.Tests;
using Engine.Contracts.Security;
using Engine.Runtime.Online;
using Engine.Storage.Tests;
using Microsoft.Playwright;

namespace App.Cloud.Tests.Approvals;

/// <summary>A waiter in the restaurant and the owner at home, each with a phone. In between are the real programs of the branch and of the cloud.</summary>
[Trait("Speed", "Slow")]
public sealed class ApprovalFromAfarTests(PostgresServer server, Browser browser) : IAsyncLifetime
{
    private GuestPlace _place = null!;
    private OnlineCloud _cloud = null!;
    private Tablet _waiter = null!;
    private Tablet _owner = null!;

    public async ValueTask InitializeAsync()
    {
        _place = await GuestPlace.OpenAsync(server);
        _cloud = new OnlineCloud(_place.Site.Pair, _place.Site.Cloud);
        _place.Site.Pair.Till.Site.Role = StaffRole.Owner;
        await _place.Site.SendAsync(new SaveStaffMember(_place.Site.Pair.Till.Site.Staff[StaffRole.Assistant], "Zain", StaffRole.Assistant));
        _waiter = await _place.SignInAsync(browser, "Zain", StaffRole.Assistant, width: 390, height: 844);
        _owner = await JoinAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await _owner.DisposeAsync();
        await _waiter.DisposeAsync();
        await _place.DisposeAsync();
    }

    [Fact]
    public async Task An_owner_allows_a_discount_on_the_phone_and_the_waiter_goes_on_within_seconds()
    {
        await OpenBillAsync();
        await AskAsync("15", "Waited too long");
        await _waiter.SeesAsync("Sent to the owner.");
        await _waiter.PictureAsync("approval-1-waiting");
        await Readable.CheckAsync(_waiter, "waiting for the owner");

        // Whatever page the owner looks at says that somebody waits.
        await _owner.SeesAsync("Requests waiting for approval: 1");
        await _owner.PictureAsync("approval-2-notice");
        await _owner.Page.Locator(".requests-notice").ClickAsync();
        var request = _owner.Page.Locator(".requests li");
        await Assertions.Expect(request).ToContainTextAsync("Discount 15%, Table 1");
        await Assertions.Expect(request).ToContainTextAsync("Waited too long");
        await Assertions.Expect(_owner.Page.Locator(".requests-notice")).ToHaveCountAsync(0);
        await _owner.PictureAsync("approval-3-request");
        await Readable.CheckBothAsync(_owner, "request");

        var start = TimeProvider.System.GetTimestamp();
        await _owner.PressExactlyAsync("Approve");
        await Assertions.Expect(_waiter.Page.Locator(".pay-discount")).ToContainTextAsync("15%", new() { Timeout = 8_000 });
        Assert.InRange(TimeProvider.System.GetElapsedTime(start).TotalSeconds, 0, 6);
        await _waiter.SeesAsync("Approved by Ayesha");
        await Assertions.Expect(request).ToHaveCountAsync(0);
        await _owner.SeesAsync("No open requests.");

        // The guest pays what the owner allowed.
        await _waiter.PressAsync("Cash");
        await _waiter.PressExactlyAsync("Exact amount");
        await _waiter.PressExactlyAsync("Record cash payment");
        await Assertions.Expect(_waiter.Page.Locator(".receipt")).ToContainTextAsync("6.00");
        Assert.Equal("Ayesha", await _place.Site.Pair.Till.Site.Raw.ReadAsync<string>("SELECT approver_name FROM exception_entries"));
    }

    [Fact]
    public async Task A_waiter_hears_that_the_owner_declined_and_can_withdraw_what_nobody_answers()
    {
        await OpenBillAsync();
        await AskAsync("20", "Regular guest");
        await _owner.GoToAsync("Alerts");
        await _owner.PressExactlyAsync("Decline");
        await _waiter.SeesAsync("Ayesha declined the request.");

        // The sheet is still open, so it can be asked once more, or a manager comes.
        await _waiter.PressExactlyAsync("Ask the owner");
        await Assertions.Expect(_owner.Page.Locator(".requests li")).ToHaveCountAsync(1, new() { Timeout = 15_000 });
        await _waiter.PressExactlyAsync("Withdraw request");
        await Assertions.Expect(_owner.Page.Locator(".requests li")).ToHaveCountAsync(0, new() { Timeout = 15_000 });
        await Assertions.Expect(_waiter.Page.GetByRole(AriaRole.Button, new() { Name = "Ask the owner" })).ToBeVisibleAsync();
    }

    private async Task OpenBillAsync()
    {
        await _waiter.PressTableAsync("1");
        await _waiter.PressExactlyAsync("Bread");
        await _waiter.PressAsync(_place.Diner.Naan.Name);
        await _waiter.PressAsync("Review items (1)");
        await _waiter.PressAsync("Save order");
        await _waiter.PressExactlyAsync("Bill");
    }

    private async Task AskAsync(string percent, string reason)
    {
        await _waiter.PressExactlyAsync("Discount");
        await _waiter.FillAsync("Percent or amount", percent);
        await _waiter.PressAsync("Apply");
        await _waiter.SeesAsync("Discount above the limit");
        await _waiter.FillAsync("Reason", reason);
        await _waiter.PressExactlyAsync("Ask the owner");
    }

    /// <summary>The clock of these programs is the real one, and so is that of the authenticator app.</summary>
    private async Task<Tablet> JoinAsync()
    {
        var phone = await browser.OpenAsync(_place.Site.Cloud.Address, 390, 844);
        await phone.Page.GotoAsync(await _cloud.InviteAsync(_cloud.Pair.Sender.BusinessId, _cloud.Pair.Sender.SiteId));
        await phone.SeesAsync("Welcome, Ayesha");
        var secret = new SecretText((await phone.Page.Locator(".secret").InnerTextAsync()).Replace(" ", string.Empty, StringComparison.Ordinal));
        await phone.Page.Locator("[autocomplete=username]").FillAsync("ayesha@example.com");
        await phone.Page.Locator("[autocomplete=new-password]").FillAsync(OnlineBrowser.Password);
        await phone.Page.Locator("[autocomplete=one-time-code]").FillAsync(SecondStep.Show(secret, DateTimeOffset.UtcNow));
        await phone.Page.Locator("form .main").ClickAsync();
        await phone.SeesAsync("Net sales");
        return phone;
    }
}
