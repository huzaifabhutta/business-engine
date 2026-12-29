using App.Site.Backups;
using App.Site.Health;
using Microsoft.Playwright;
using Modules.Restaurant;

namespace App.Screens.Tests;

[Trait("Speed", "Slow")]
public sealed class HealthScreenTests(Browser browser)
{
    [Theory]
    [InlineData(1280, 800)]
    [InlineData(390, 844)]
    public async Task Staff_see_what_the_computer_needs_until_someone_has_done_it(int width, int height)
    {
        var free = 5L;
        await using var node = await RestaurantNode.OpenAsync(browser);
        node.Node.Change = options => options with
        {
            Modules = [new RestaurantModule()],
            ReadFreeSpace = _ => Interlocked.Read(ref free),
            BackupTimes = new BackupTimes { Pause = TimeSpan.FromMilliseconds(50) },
            HealthTimes = new HealthTimes { Pause = TimeSpan.FromMilliseconds(50) },
        };
        await node.Node.RestartAsync(() => node.Node.DamageAsync(
            """
            DROP TRIGGER site_settings_refuse_update;
            UPDATE site_settings SET applied_at = '2026-01-01T00:00:00.0000000Z';
            INSERT INTO sync_state (business_id, site_id, confirmed_number, difference_count) SELECT business_id, site_id, 0, 0 FROM site_settings LIMIT 1;
            """));
        var waiter = await node.AddAsync("Sana", RestaurantNode.StaffPin, width, height);
        var line = waiter.Page.Locator(".health");
        await Assertions.Expect(line).ToContainTextAsync("The computer is nearly full.");
        await Assertions.Expect(line).ToContainTextAsync("No backup for two days.");
        await Assertions.Expect(line).ToContainTextAsync("The online copy is more than a day old.");
        Assert.True(await waiter.Page.EvaluateAsync<bool>("document.documentElement.scrollWidth <= innerWidth"));
        await waiter.PictureAsync($"health-1-{width}");
        await line.ClickAsync();
        await waiter.SeesAsync("Empty the recycle bin");
        await waiter.SeesAsync("There was not enough space for the backup.");
        await waiter.PictureAsync($"health-2-{width}");
        await waiter.Page.Keyboard.PressAsync("Escape");

        Interlocked.Exchange(ref free, 50_000_000_000);
        await Assertions.Expect(line).Not.ToContainTextAsync("nearly full", new() { Timeout = 40_000 });
        await waiter.PressExactlyAsync("اردو");
        await Assertions.Expect(line).ToContainTextAsync("آن لائن کاپی ایک دن سے زیادہ پرانی ہے۔");
        await waiter.PictureAsync($"health-3-urdu-{width}");
    }
}
