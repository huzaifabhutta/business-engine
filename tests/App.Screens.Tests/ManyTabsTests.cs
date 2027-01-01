using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace App.Screens.Tests;

/// <summary>A browser opens only six connections to the same address, and a page needs one all the time to hear what changed.</summary>
[Trait("Speed", "Slow")]
public sealed partial class ManyTabsTests(Browser browser)
{
    [Fact]
    public async Task The_eighth_tab_opens_like_the_first_one_and_every_tab_hears_what_changed()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var first = await node.AddAsync("Sana", RestaurantNode.StaffPin);
        await Assertions.Expect(first.TableCard("1")).ToBeVisibleAsync();
        var tabs = new List<IPage> { first.Page };
        while (tabs.Count < 8)
        {
            tabs.Add(await first.Page.Context.NewPageAsync());
            await tabs[^1].GotoAsync(first.Page.Url);
            await Assertions.Expect(tabs[^1].Locator("[data-table='1']")).ToBeVisibleAsync();
        }

        await first.PressTableAsync("1");
        await first.PressExactlyAsync("Tandoor");
        await first.PressAsync("Naan Rs 40");
        await first.PressAsync("Save order");
        foreach (var tab in tabs.Skip(1)) await Assertions.Expect(tab.Locator("[data-table='1']")).ToHaveAccessibleNameAsync(Amount());

        // The tab that opened the connection goes away, and the others still hear everything.
        await first.Page.CloseAsync();
        await tabs[1].GetByRole(AriaRole.Button, new() { Name = "Sign out" }).First.ClickAsync();
        foreach (var tab in tabs.Skip(1)) await Assertions.Expect(tab.GetByText("Select your account")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task A_browser_without_shared_connections_gives_the_one_of_a_hidden_tab_back_and_reads_again_when_it_is_shown()
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var tablet = await node.AddUnknownAsync();
        await tablet.Page.AddInitScriptAsync("delete window.SharedWorker");
        await tablet.Page.ReloadAsync();
        var asked = tablet.Page.WaitForRequestAsync("**/v1/changes");
        await node.ConnectAsync(tablet, "Sana", RestaurantNode.StaffPin);
        var connection = await asked;
        await Assertions.Expect(tablet.TableCard("1")).ToBeVisibleAsync();

        var ended = new TaskCompletionSource();
        tablet.Page.RequestFailed += (_, request) => { if (request == connection) ended.TrySetResult(); };
        await ShowAsync("hidden");
        await ended.Task.WaitAsync(TimeSpan.FromSeconds(8), TestContext.Current.CancellationToken);
        var other = await node.AddAsync("Hamza", RestaurantNode.StaffPin);
        await other.PressTableAsync("1");
        await other.PressExactlyAsync("Tandoor");
        await other.PressAsync("Naan Rs 40");
        await other.PressAsync("Save order");
        await other.SeesAsync("Order saved");
        await tablet.TableSaysAsync("1", "Free");
        await ShowAsync("visible");
        await tablet.TableSaysAsync("1", "Rs 40");

        Task ShowAsync(string state) => tablet.Page.EvaluateAsync(
            "state => { Object.defineProperty(document, 'visibilityState', { value: state, configurable: true }); document.dispatchEvent(new Event('visibilitychange')); }", state);
    }

    /// <summary>A lost request gives no error. A page that only waits would show old orders, and nobody would know.</summary>
    /// <param name="script">Where the silence is: the shared connection itself, or its request.</param>
    [Theory]
    [InlineData("window.SharedWorker = class { port = { postMessage() {}, close() {} }; };")]
    [InlineData("delete window.SharedWorker; const ask = window.fetch; let lost = 0; window.fetch = (to, how) => to === '/v1/changes' && lost++ === 0 ? new Promise(() => {}) : ask(to, how);")]
    public async Task A_page_whose_connection_says_nothing_at_all_opens_another_one(string script)
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var tablet = await node.AddAsync("Sana", RestaurantNode.StaffPin);
        await tablet.Page.AddInitScriptAsync(script);
        await tablet.Page.ReloadAsync();
        await tablet.TableSaysAsync("1", "Free");
        var other = await node.AddAsync("Hamza", RestaurantNode.StaffPin);
        await other.PressTableAsync("1");
        await other.PressExactlyAsync("Tandoor");
        await other.PressAsync("Naan Rs 40");
        await other.PressAsync("Save order");
        await other.SeesAsync("Order saved");
        await Assertions.Expect(tablet.TableCard("1")).ToHaveAccessibleNameAsync(Amount(), new() { Timeout = 15_000 });
    }

    [GeneratedRegex(@"Rs\s40")]
    private static partial Regex Amount();
}
