using App.Site.Practice;
using App.Site.Sharing;
using App.Site.Tests;
using App.Site.Tests.Taxes;
using Engine.Contracts.Cash;
using Engine.Contracts.Security;
using Engine.Contracts.Settings;
using Engine.Contracts.Tax;
using Microsoft.Playwright;
using Modules.Restaurant;

namespace App.Screens.Tests;

/// <summary>The switch between real sales and the sandbox in a browser.</summary>
[Trait("Speed", "Slow")]
public sealed class EnvironmentScreenTests(Browser browser)
{
    private const string Notice = "Sandbox. Sales here are not real.";

    [Theory]
    [InlineData(1280, 800)]
    [InlineData(390, 844)]
    public async Task A_device_changes_to_the_sandbox_and_back_with_one_switch_and_nobody_approves_it_again(int width, int height)
    {
        await using var service = await PunjabSimulator.StartAsync();
        await using var restaurant = await RestaurantNode.OpenAsync(browser, taxService: service.Address);
        var node = restaurant.Node;
        await using var device = await restaurant.AddAsync("Sana", RestaurantNode.StaffPin, width, height);
        await Assertions.Expect(Mark(device, width)).ToBeVisibleAsync();
        await Assertions.Expect(Switch(device)).ToHaveCountAsync(0);
        await Readable.CheckBothAsync(device, "sandbox before going live", $"sandbox-{width}");

        await GoLiveAsync(node);
        await device.Page.ReloadAsync();
        await device.SeesAsync("Select your account");
        await Assertions.Expect(device.Page.GetByText(Notice)).ToHaveCountAsync(0);
        await Assertions.Expect(Switch(device)).ToHaveCountAsync(0);

        await OpenSandboxAsync(node);
        await Assertions.Expect(Half(device, "Live")).ToHaveAttributeAsync("aria-current", "true", new() { Timeout = 15_000 });
        await Readable.CheckBothAsync(device, "sign-in with the switch", $"environment-live-{width}");
        await Half(device, "Sandbox").ClickAsync();
        await device.SeesAsync(Notice);
        await Assertions.Expect(Half(device, "Sandbox")).ToHaveAttributeAsync("aria-current", "true");
        await Readable.CheckBothAsync(device, "sign-in in the sandbox", $"environment-sandbox-{width}");
        Assert.DoesNotContain("connect", device.Page.Url, StringComparison.Ordinal);

        await device.SignInAsync("Sana", RestaurantNode.StaffPin);
        await Assertions.Expect(Mark(device, width)).ToBeVisibleAsync();
        await Assertions.Expect(Switch(device)).ToHaveCountAsync(0);
        await Readable.CheckBothAsync(device, "a page of the sandbox", $"environment-page-{width}");
        await device.PressAsync("Sign out");
        await Half(device, "Live").ClickAsync();
        await device.SeesAsync("Select your account");
        await Assertions.Expect(device.Page.GetByText(Notice)).ToHaveCountAsync(0);

        // While real sales are made, there is no switch that somebody could touch by mistake.
        await device.SignInAsync("Sana", RestaurantNode.StaffPin);
        await Assertions.Expect(Switch(device)).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task A_tablet_on_the_wi_fi_finds_the_sandbox_too()
    {
        await using var service = await PunjabSimulator.StartAsync();
        await using var restaurant = await RestaurantNode.OpenAsync(browser, taxService: service.Address);
        var node = restaurant.Node;
        node.Change = options => options with { ReadNetworks = () => ["[::1]"], SharingPause = TimeSpan.FromMilliseconds(50), SandboxTimes = new() };
        await node.RestartAsync(null, new RestaurantModule());
        await node.Counter.SendAsync(new ShareOverNetwork(true));
        await GoLiveAsync(node);
        for (var i = 0; node.Node.AddressForOthers is null && i < 500; i++) await Task.Delay(20, TestContext.Current.CancellationToken);

        var tablet = await browser.OpenAsync(new Uri(node.Node.AddressForOthers!), 800, 1280);
        await using var closing = tablet;
        var devtools = await tablet.Page.Context.NewCDPSessionAsync(tablet.Page);
        await devtools.SendAsync("Security.setIgnoreCertificateErrors", new() { ["ignore"] = true });
        await tablet.Page.GotoAsync("/");
        await restaurant.ConnectAsync(tablet, "Sana", RestaurantNode.StaffPin);

        await using var counter = await restaurant.AddAsync("Sana", RestaurantNode.StaffPin, 1280, 800);

        // Every device that is approved by now comes along.
        await OpenSandboxAsync(node);
        await tablet.PressAsync("Sign out");
        await tablet.SeesAsync("Select your account");
        await Half(tablet, "Sandbox").ClickAsync();
        await tablet.SeesAsync(Notice);
        await tablet.SignInAsync("Sana", RestaurantNode.StaffPin);
        await Assertions.Expect(Mark(tablet, 800)).ToBeVisibleAsync();
        await tablet.PressAsync("Sign out");
        await Half(tablet, "Live").ClickAsync();
        await Assertions.Expect(tablet.Page.GetByText(Notice)).ToHaveCountAsync(0);
        Assert.StartsWith("https://[::1]:", tablet.Page.Url, StringComparison.Ordinal);

        // Two devices are in it when a manager turns it off: one at work, and one where people sign in.
        var real = tablet.Page.Url;
        await Half(tablet, "Sandbox").ClickAsync();
        await tablet.SignInAsync("Sana", RestaurantNode.StaffPin);
        await Assertions.Expect(Mark(tablet, 800)).ToBeVisibleAsync();
        await counter.PressAsync("Sign out");
        await Half(counter, "Sandbox").ClickAsync();
        await counter.SeesAsync(Notice);
        await node.Counter.SendAsync(new OpenTestDatabase(false));
        foreach (var device in new[] { tablet, counter })
        {
            await Assertions.Expect(device.Page.Locator(".sandbox, .environment")).ToHaveCountAsync(0, new() { Timeout = 15_000 });
            await device.SeesAsync("Select your account");
        }

        Assert.Equal(new Uri(real).Authority, new Uri(tablet.Page.Url).Authority);
    }

    private static ILocator Switch(Tablet device) => device.Page.Locator(".environment");

    /// <summary>A narrow screen says it in one word, in the bar that it has at the top anyway.</summary>
    private static ILocator Mark(Tablet device, int width) => device.Page.Locator(width > 900 ? ".work > .sandbox" : "header .sandbox-mark");

    private static ILocator Half(Tablet device, string name) => Switch(device).GetByText(name, new() { Exact = true });

    /// <summary>Its program needs a moment to start, longer on a busy computer. A page looks for it every three seconds.</summary>
    private static async Task OpenSandboxAsync(TestNode node)
    {
        await node.Counter.SendAsync(new OpenTestDatabase(true));
        for (var i = 0; (await node.Counter.AskAsync(new ReadTestDatabase())).State != TestDatabaseState.Open && i < 1_500; i++)
            await Task.Delay(20, TestContext.Current.CancellationToken);
    }

    private static async Task GoLiveAsync(TestNode node)
    {
        var today = (await node.Counter.AskAsync(new ReadOpenDay())).BusinessDate;
        await node.Counter.SendAsync(new ChangeTaxRates(today, [new("standard", "Cash", 16), new("standard", "Digital", 8)], IsConfirmed: true));
        var before = node.Node;
        await node.Counter.SendAsync(new GoLive(new Dictionary<string, string> { ["1"] = "700001", ["2"] = "700002" }));
        for (var i = 0; ReferenceEquals(before, node.Node) && i < 500; i++) await Task.Delay(20, TestContext.Current.CancellationToken);
        await node.Counter.SignInAsync(node.Staff[StaffRole.Owner], TestNode.OwnerPin);
    }
}
