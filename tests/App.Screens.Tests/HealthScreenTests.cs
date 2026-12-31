using App.Site.Backups;
using App.Site.Health;
using Engine.Core.Licences;
using Engine.Runtime.Licences;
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
        await Assertions.Expect(line).ToContainTextAsync("Storage is almost full.");
        await Assertions.Expect(line).ToContainTextAsync("No backup for two days.");
        await Assertions.Expect(line).ToContainTextAsync("The online copy is more than one day old.");
        Assert.True(await waiter.Page.EvaluateAsync<bool>("document.documentElement.scrollWidth <= innerWidth"));
        await waiter.PictureAsync($"health-1-{width}");
        await line.ClickAsync();
        await waiter.SeesAsync("Empty the recycle bin");
        await waiter.SeesAsync("Not enough storage for the backup.");
        await waiter.PictureAsync($"health-2-{width}");
        await waiter.Page.Keyboard.PressAsync("Escape");

        Interlocked.Exchange(ref free, 50_000_000_000);
        await Assertions.Expect(line).Not.ToContainTextAsync("almost full", new() { Timeout = 40_000 });
        await waiter.PressExactlyAsync("اردو");
        await Assertions.Expect(line).ToContainTextAsync("آن لائن کاپی ایک دن سے زیادہ پرانی ہے۔");
        await waiter.PictureAsync($"health-3-urdu-{width}");
    }

    [Theory]
    [InlineData(1280, 800)]
    [InlineData(390, 844)]
    public async Task Staff_see_when_the_licence_ends_and_afterwards_pay_what_is_open_but_begin_nothing_new(int width, int height)
    {
        using var service = LicenceKey.Create();
        await using var node = await RestaurantNode.OpenAsync(browser);
        node.Node.Change = options => options with { Modules = [new RestaurantModule()], LicenceKeys = [service.PublicKey] };
        await node.Node.RestartAsync(() => node.Node.DamageAsync("INSERT INTO site_settings (business_id, site_id, version, settings_json, applied_at) "
            + "SELECT business_id, site_id, version + 1, REPLACE(settings_json, '\"Test\"', '\"Live\"'), applied_at FROM site_settings"));
        using var folder = App.Site.DataFolder.LookInto(node.Node.Folder, null);
        var computer = folder.FindComputerKey([service.PublicKey])!;
        await RenewAsync(1, DateTimeOffset.UtcNow.AddDays(5));

        await using var waiter = await node.AddAsync("Sana", RestaurantNode.StaffPin, width, height);
        var line = waiter.Page.Locator(".health");
        await Assertions.Expect(line).ToContainTextAsync($"The licence ends on {TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow.AddDays(5), TimeZoneInfo.Local):dd-MM-yyyy}.");
        await line.ClickAsync();
        await waiter.SeesAsync("The licence is then renewed automatically.");
        await waiter.PictureAsync($"licence-1-{width}");
        await waiter.Page.Keyboard.PressAsync("Escape");

        await RenewAsync(2, DateTimeOffset.UtcNow.AddMinutes(-1));
        await waiter.Page.ReloadAsync();
        await Assertions.Expect(line).ToContainTextAsync("The licence has ended. New orders cannot be started.");
        await waiter.PressExactlyAsync("اردو");
        await Assertions.Expect(line).ToContainTextAsync("لائسنس ختم ہو گیا ہے۔");
        Assert.True(await waiter.Page.EvaluateAsync<bool>("document.documentElement.scrollWidth <= innerWidth"));
        await waiter.PictureAsync($"licence-2-urdu-{width}");
        await waiter.PressExactlyAsync("English");
        await waiter.PressTableAsync("2");
        await waiter.PressExactlyAsync("Drinks");
        await waiter.PressAsync("Mint Margarita");
        if (width < 600) await waiter.PressAsync("Review items (1)");
        await waiter.PressAsync("Save order");
        await waiter.SeesAsync("The licence has ended. Orders that are open can still be paid.");
        await waiter.PictureAsync($"licence-3-{width}");

        Task RenewAsync(int number, DateTimeOffset end) => node.Node.SendInsideAsync(new ReceiveLicence(
            service.Sign(new Licence(node.Node.Business, node.Node.Site, computer, number, end.AddDays(-35), end))));
    }
}
