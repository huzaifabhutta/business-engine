using Engine.Storage.Tests;
using Microsoft.Playwright;
using Modules.Restaurant;

namespace App.Screens.Tests;

[Trait("Speed", "Slow")]
public sealed class DamageScreenTests(Browser browser)
{
    [Theory]
    [InlineData(1280, 800)]
    [InlineData(390, 844)]
    public async Task Every_page_shows_what_to_do_in_both_languages_until_the_records_are_repaired(int width, int height)
    {
        await using var node = await RestaurantNode.OpenAsync(browser);
        var tablet = await node.AddAsync("Sana", RestaurantNode.StaffPin, width, height);
        var (file, copy) = (Path.Combine(node.Node.Folder, "site.db"), Path.Combine(node.Node.Folder, "good"));
        node.Node.Change = options => options with { Modules = [new RestaurantModule()], Cloud = new Uri("https://cloud.example") };
        await node.Node.RestartAsync(async () =>
        {
            File.Copy(file, copy);
            await DamagedFile.MakeAsync(file);
        });

        // The page was open all the time, and nobody pressed anything.
        await tablet.SeesAsync("Selling has stopped.");
        await tablet.SeesAsync("Do not delete anything");
        await tablet.SeesAsync("Write each order on paper");
        await tablet.SeesAsync("Contact support immediately");
        await Assertions.Expect(tablet.Page.GetByRole(AriaRole.Link)).ToHaveCountAsync(0);
        await tablet.Page.GetByText("Information for support").ClickAsync();
        await tablet.Page.WaitForResponseAsync("**/screens/start.json");
        await tablet.Page.WaitForTimeoutAsync(300);
        await Assertions.Expect(tablet.Page.Locator("details .code").First).ToBeVisibleAsync();
        await tablet.SeesAsync("The records are restored on the main computer, in its program.");
        // This page has to work when little else does, so it is a plain one.
        await Assertions.Expect(tablet.Page.Locator(".door")).ToHaveCountAsync(0);
        await tablet.PictureAsync($"damage-1-{width}");
        await Readable.CheckAsync(tablet, "damaged records");
        await tablet.PressExactlyAsync("اردو");
        await tablet.SeesAsync("فروخت رک گئی ہے۔");
        await Assertions.Expect(tablet.Page.Locator(".steps li")).ToHaveCountAsync(3);
        Assert.True(await tablet.Page.EvaluateAsync<bool>("document.documentElement.scrollWidth <= innerWidth"));
        await tablet.PictureAsync($"damage-2-urdu-{width}");
        await Readable.CheckAsync(tablet, "damaged records in Urdu");
        await tablet.PressExactlyAsync("English");

        // The same person goes on without a new PIN.
        node.Node.Change = options => options with { Modules = [new RestaurantModule()] };
        await node.Node.RestartAsync(() =>
        {
            File.Copy(copy, file, overwrite: true);
            return Task.CompletedTask;
        });
        await Assertions.Expect(tablet.TableCard("1")).ToBeVisibleAsync(new() { Timeout = 15_000 });
    }
}
