using App.Site.Recovery;
using Microsoft.Playwright;
using Modules.Restaurant;

namespace App.Screens.Tests;

[Trait("Speed", "Slow")]
public sealed class AccessScreenTests(Browser browser)
{
    [Fact]
    public async Task The_link_connects_this_browser_as_the_counter_and_leaves_no_trace_in_the_address()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        node.Node.Change = options => options with { Modules = [new RestaurantModule()] };
        NewAccess access = null!;
        await node.Node.RestartAsync(async () => access = await SiteAccess.RunAsync(node.Node.Options(), "1", TestContext.Current.CancellationToken));
        var hash = access.Link.Reveal()[access.Link.Reveal().IndexOf('#', StringComparison.Ordinal)..];

        var counter = await node.AddUnknownAsync();
        await counter.SeesAsync("Request approval");
        await counter.Page.GotoAsync("about:blank");
        await counter.Page.GotoAsync($"/{hash}");
        await counter.SeesAsync("Select your account");
        Assert.DoesNotContain("connect", counter.Page.Url, StringComparison.Ordinal);
        await counter.SignInAsync("Ayesha", access.Pin.Reveal());
        await Assertions.Expect(counter.TableCard("1")).ToBeVisibleAsync();
        await counter.GoToAsync("Cash drawer");
        await counter.PictureAsync("access-1-cash");
    }

    [Fact]
    public async Task A_link_that_someone_sent_does_nothing_on_another_device()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var tablet = await node.AddUnknownAsync();
        await tablet.SeesAsync("Request approval");
        var before = await tablet.Page.EvaluateAsync<string>("localStorage.getItem('device')");

        // For the browser, this is another computer with the same pages.
        await tablet.Page.RouteAsync("http://10.0.0.7/**", async route =>
        {
            var url = new Uri(node.Node.Node.Address, new Uri(route.Request.Url).PathAndQuery);
            await route.FulfillAsync(new() { Response = await route.FetchAsync(new() { Url = url.ToString() }) });
        });
        await tablet.Page.GotoAsync($"http://10.0.0.7/#/connect/{Guid.NewGuid()}/{new string('e', 64)}");
        await tablet.SeesAsync("Request approval");
        Assert.DoesNotContain(new string('e', 64), await tablet.Page.EvaluateAsync<string>("localStorage.getItem('device')"), StringComparison.Ordinal);
        Assert.NotNull(before);
    }
}
