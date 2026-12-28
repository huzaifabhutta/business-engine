using Engine.Contracts.Items;
using Engine.Contracts.Receipts;
using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Core.Amounts;
using Engine.Runtime.Items;
using Engine.Runtime.Settings;
using Engine.Storage.Sync;
using Engine.Storage.Tests.Sales;
using Modules.Restaurant.Tables;

namespace Engine.Storage.Tests.Sync;

public sealed class SiteSettingsTests(PostgresServer server)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_price_from_the_cloud_is_used_from_now_on_and_old_bills_stay_as_they_were()
    {
        await using var pair = await OpenManagedAsync();
        var till = pair.Till;
        var old = till.Example(Till.Pay(PaymentMethod.Cash, 2_204));
        await till.SendAsync(new CompleteSale(old));
        var before = await till.SendAsync(new IssueReceipt(old.SaleId, ReceiptMedium.Paper));

        await pair.SendToCloudAsync(new SaveItem(till.Large with { Price = new Money(1_900), Name = "Very large" }));
        await pair.DownloadAsync();
        var item = Assert.Single(await till.Site.AskAsync(new FindItems("Very large")));
        Assert.Equal(1_900, item.Price);
        var after = await till.SendAsync(new IssueReceipt(old.SaleId, ReceiptMedium.Paper));
        Assert.Equal(before.Lines.Select(l => (l.Name, l.UnitPrice, l.Total)), after.Lines.Select(l => (l.Name, l.UnitPrice, l.Total)));

        // The screens hear of it, and the cloud does not get its own rows back.
        Assert.Equal(2, (await till.Site.EventsAsync()).Count(e => e.Type == "settings.received"));
        Assert.Equal(2, await till.Site.Raw.ReadAsync<int>("SELECT COUNT(*) FROM audit_entries WHERE action = 'settings.received'"));
        var waiting = (await pair.Outbox.ReadNextAsync(Cancel))!;
        Assert.DoesNotContain(waiting.Entries, e => e.Table is "items" or "site_settings" || e.Table.StartsWith("restaurant_", StringComparison.Ordinal));
    }

    [Fact]
    public async Task The_site_has_exactly_the_settings_of_the_cloud_also_after_removals_and_swapped_codes()
    {
        await using var pair = await OpenManagedAsync();
        var (hall, roof) = (new Area(Guid.NewGuid(), "Hall", 1, true), new Area(Guid.NewGuid(), "Roof", 2, true));
        await pair.SendToCloudAsync(new SaveArea(hall));
        await pair.SendToCloudAsync(new SaveArea(roof));
        await pair.DownloadAsync();
        await CheckSameAsync(pair);

        var (large, small) = (pair.Till.Large, pair.Till.Small);
        await pair.SendToCloudAsync(new SaveItem(large with { Code = "X" }));
        await pair.SendToCloudAsync(new SaveItem(small with { Code = large.Code }));
        await pair.SendToCloudAsync(new SaveItem(large with { Code = small.Code }));
        await pair.Cloud.TamperAsync("restaurant_areas", $"DELETE FROM restaurant_areas WHERE area_id = '{hall.AreaId}'");
        await pair.DownloadAsync();
        await CheckSameAsync(pair);
        Assert.Equal(1, await pair.Till.Site.Raw.ReadAsync<int>("SELECT COUNT(*) FROM restaurant_areas"));
        Assert.False(await pair.DownloadAsync());

        // Something got lost at the site. All settings together repair it, and the screens have nothing to read again.
        await pair.Till.Site.Raw.ExecuteAsync("UPDATE sync_state SET is_receiving = 1; DELETE FROM items; UPDATE sync_state SET is_receiving = 0");
        Assert.False(await pair.DownloadAsync(isComplete: true));
        await CheckSameAsync(pair);
    }

    [Fact]
    public async Task The_site_refuses_to_change_what_the_cloud_manages_but_goes_on_with_its_work()
    {
        await using var pair = await OpenManagedAsync();
        var till = pair.Till;
        Assert.Equal("settings.managed-in-cloud", await till.RefusalAsync(new SaveItem(till.Large with { Price = new Money(1) })));
        Assert.Equal("settings.managed-in-cloud", await till.RefusalAsync(new SaveArea(new Area(Guid.NewGuid(), "Hall", 1, true))));
        Assert.Equal("settings.managed-in-cloud", await till.RefusalAsync(new ApplySettings(Sample.Settings(till.Site.Staff))));

        // PINs belong to the site, and so does everything that is sold.
        await till.SendAsync(new SetPin(till.Site.Staff[StaffRole.Operator], new SecretText("73164208")));
        await MixedWork.DoAsync(till);
        await pair.SendAllAsync();
        await MixedWork.CheckReportsAsync(pair, new DateOnly(2026, 12, 28), new DateOnly(2026, 12, 28));
    }

    [Fact]
    public async Task Settings_that_would_stop_the_site_are_refused_and_the_old_ones_stay()
    {
        await using var pair = await OpenManagedAsync();
        var site = pair.Till.Site;
        var good = (await pair.CloudSettings.ReadAsync(pair.Sender, 0, Cancel))!;
        var before = await pair.Outbox.ReadSettingsVersionAsync(Cancel);
        var settings = good.Rows.Last(r => r.Table == "site_settings");
        var faults = new[]
        {
            // A module that only a newer program has, no settings that can be read, and a row that breaks in the middle.
            good.Rows.Append(settings with { RowJson = settings.RowJson.Replace("restaurant", "pharmacy", StringComparison.Ordinal).Replace("\"version\": 1", "\"version\": 9", StringComparison.Ordinal) }),
            good.Rows.Append(settings with { RowJson = settings.RowJson.Replace("\"version\": 1", "\"version\": 9", StringComparison.Ordinal).Replace("Asia/Karachi", "Asia/Nowhere", StringComparison.Ordinal) }),
            good.Rows.Append(new SettingsRow("restaurant_place_groups", false, """{"business_id": null}""")),
        };
        foreach (var rows in faults)
        {
            await Assert.ThrowsAnyAsync<Exception>(() => pair.Till.SendAsync(new ReceiveSettings(new SettingsDownload(good.Version + 5, true, [.. rows]))));
            Assert.Equal(before, await pair.Outbox.ReadSettingsVersionAsync(Cancel));
            await SiteOutboxTests.SellAsync(pair.Till);
        }

        await CheckSameAsync(pair);
        Assert.Equal(3, await site.Raw.ReadAsync<int>("SELECT COUNT(*) FROM documents"));
    }

    private static async Task CheckSameAsync(SyncPair pair)
    {
        foreach (var table in SettingsTables.All(pair.Till.Site.Modules.Structures)) await pair.CheckSameAsync(table);
    }

    private async Task<SyncPair> OpenManagedAsync()
    {
        var pair = await SyncPair.OpenAsync(server);
        await pair.SendAllAsync();
        await pair.CloudSettings.ManageAsync(pair.Sender.BusinessId, Cancel);
        await pair.DownloadAsync();
        await pair.SendAllAsync();
        return pair;
    }
}
